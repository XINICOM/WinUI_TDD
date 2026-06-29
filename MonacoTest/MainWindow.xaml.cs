using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Foundation;
using Windows.Foundation.Collections;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace MonacoTest
{
    /// <summary>
    /// An empty window that can be used on its own or navigated to within a Frame.
    /// </summary>
    public sealed partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            // 设置标题栏
            ExtendsContentIntoTitleBar = true;
            SetTitleBar(AppTitleBar);
            if (ExtendsContentIntoTitleBar)
            {
                AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Standard;
            }

            InitWebView();
        }

        private async void InitWebView()
        {
            await WebView.EnsureCoreWebView2Async();
            string folderPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "MonacoEditor");

            Debug.WriteLine(folderPath);
            WebView.CoreWebView2.SetVirtualHostNameToFolderMapping("myapp.local", folderPath, Microsoft.Web.WebView2.Core.CoreWebView2HostResourceAccessKind.Allow);
            WebView.Source = new Uri("https://myapp.local/index.html");
        }
    }
}
