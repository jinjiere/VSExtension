using Microsoft;
using Microsoft.VisualStudio.ComponentModelHost;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Text.Classification;
using Microsoft.VisualStudio.Text.Operations;
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace TestPackage;



[PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
[Guid("fc765e40-6ec8-4ac4-865b-7ff83ebf7497")]
[ProvideAutoLoad(UIContextGuids.NoSolution, PackageAutoLoadFlags.BackgroundLoad)] // Ensure it loads when VS starts
public sealed class TestPackageMain : AsyncPackage
{
    protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
    {
        try
        {
            await this.JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);

            // MEF components
            var componentModel = (IComponentModel)await GetServiceAsync(typeof(SComponentModel));
            Assumes.Present(componentModel);
            var navigatorService = componentModel.GetService<ITextStructureNavigatorSelectorService>();
            var formatMapService = componentModel.GetService<IEditorFormatMapService>();
            Assumes.Present(navigatorService);
            Assumes.Present(formatMapService);

            SearchWindow.ShowCentered();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Initialization failed: {ex.Message}");
        }
    }
}



public partial class SearchWindow : Window, IVsBroadcastMessageEvents
{
    private IVsShell _vsShell;
    private uint _broadcastCookie;

    private const uint WM_ACTIVATEAPP = 0x001C;

    public SearchWindow()
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        InitializeComponent();

        Width  = 600;
        Height = 400;

        Loaded += (s, e) =>
        {
            SearchTextBox.Focus();
            Keyboard.Focus(SearchTextBox);
        };

        // Get VS services
        _vsShell = Package.GetGlobalService(typeof(SVsShell)) as IVsShell;
        
        // Subscribe to VS broadcast messages (WM_ACTIVATEAPP)
        _vsShell?.AdviseBroadcastMessages(this, out _broadcastCookie);
        
        Closed += OnWindowClosed;
    }



    // IVsBroadcastMessageEvents implementation
    public int OnBroadcastMessage(uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WM_ACTIVATEAPP)
        {
            bool isActivating = wParam != IntPtr.Zero;
            Debug.WriteLine($"WM_ACTIVATEAPP: isActivating={isActivating}");
            
            // Hide/show window based on VS activation state
            _ = Dispatcher.BeginInvoke(new Action(() =>
            {
                if (isActivating)
                    Show();
                else
                    Hide();
            }));
        }
        return 0; // S_OK
    }



    private void OnWindowClosed(object sender, EventArgs e)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        // Unsubscribe from broadcast messages
        if (_broadcastCookie != 0 && _vsShell != null)
        {
            _vsShell.UnadviseBroadcastMessages(_broadcastCookie);
            _broadcastCookie = 0;
        }

        _vsShell = null;
    }



    private void MainBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Allow dragging the window by clicking on the border area
        if (e.ButtonState == MouseButtonState.Pressed)
            DragMove();
    }



    private void Window_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        Debug.WriteLine("Window_PreviewMouseDown");
        // When clicking anywhere on the window, ensure it's activated and can receive input
        if (!IsActive)
            Activate();
    }



    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        Debug.WriteLine($"Key pressed: {e.Key}");
        
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
        else if (e.Key == Key.Down && ResultsListBox.Items.Count > 0)
        {
            // Move focus to results list
            ResultsListBox.Focus();
            if (ResultsListBox.SelectedIndex < 0)
                ResultsListBox.SelectedIndex = 0;
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && ResultsListBox.Items.Count > 0)
        {
            // Navigate to first result if none selected
            if (ResultsListBox.SelectedIndex < 0)
                ResultsListBox.SelectedIndex = 0;
            //NavigateToSelectedResult();
            e.Handled = true;
        }
    }



    private void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        string query = SearchTextBox.Text;

        // Update placeholder visibility
        PlaceholderText.Visibility = string.IsNullOrEmpty(query) 
            ? Visibility.Visible 
            : Visibility.Collapsed;

        // Update clear button visibility
        ClearButton.Visibility = string.IsNullOrEmpty(query) 
            ? Visibility.Collapsed 
            : Visibility.Visible;
    }



    private void ClearButton_Click(object sender, RoutedEventArgs e)
    {
        SearchTextBox.Text = "";
        SearchTextBox.Focus();
    }

    

    // Static method to show the window centered on VS
    public static void ShowCentered()
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        var window = new SearchWindow();
        // Don't set Owner - it can cause focus issues

        window.Show();
        window.Activate();
        window.SearchTextBox.Focus();
    }
}
