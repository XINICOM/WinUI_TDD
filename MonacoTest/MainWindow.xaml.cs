using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.Web.WebView2.Core;
using Microsoft.Windows.Storage.Pickers;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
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

        /// <summary>
        /// 初始化 WebView2 使其实现 MonacoEditor 功能
        /// </summary>
        private async void InitWebView()
        {
            await WebView.EnsureCoreWebView2Async();
            string folderPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "MonacoEditor");
            WebView.CoreWebView2.SetVirtualHostNameToFolderMapping("myapp.local", folderPath, CoreWebView2HostResourceAccessKind.Allow);
            WebView.Source = new Uri("https://myapp.local/index.html");

            WebView.WebMessageReceived += WebView_WebMessageReceived;


        }

        private void WebView_WebMessageReceived(WebView2 sender, CoreWebView2WebMessageReceivedEventArgs args)
        {
            string message = args.TryGetWebMessageAsString();
            if (message == "MONACO_READY")
            {
                Debug.WriteLine("READY!!!");
                return;
            }
            string[] messageLines = [.. message.Split(Environment.NewLine).Select(x => ">>>" + x)];
            // todo
            Debug.WriteLine("====================" + DateTime.Now + "====================");
            Debug.WriteLine(string.Join(Environment.NewLine, messageLines));
        }

        private async void Submit_ClickAsync(object sender, RoutedEventArgs e)
        {
            // todo
            string script = "monaco.editor.getModels()[0].getValue();";
            string content = await WebView.CoreWebView2.ExecuteScriptAsync(script);
            Debug.WriteLine(content);
        }

        private async void Set_ClickAsync(object sender, RoutedEventArgs e)
        {
            string newCode = "// 这是新代码";
            string script = $"monaco.editor.getModels()[0].setValue('{newCode}');";
            await WebView.CoreWebView2.ExecuteScriptAsync(script);
        }

        private async void Action_ClickAsync(object sender, RoutedEventArgs e)
        {
            string script = """
                monaco.editor.defineTheme('custom-theme', {
                    base: 'vs-dark',
                    inherit: true,
                    rules: [{ background: '333333' }],
                    colors: {
                        'editor.background': '#1e1e1e'
                    }
                });

                monaco.editor.create(container, {
                    theme: 'custom-theme',
                });
                """;
            await WebView.CoreWebView2.ExecuteScriptAsync(script);
        }

        private async void OpenFile_ClickAsync(object sender, RoutedEventArgs e)
        {
            var fp = new FileOpenPicker(AppWindow.Id)
            {
                SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
                CommitButtonText = "选择文件夹",
                ViewMode = PickerViewMode.List,
            };
            fp.FileTypeFilter.Add("*");
            var result = await fp.PickSingleFileAsync();
            if (result is not null)
            {
                try
                {
                    string fileContent = await File.ReadAllTextAsync(result.Path);
                    string escapedContent = fileContent.Replace("\\", "\\\\")
                                                       .Replace("\"", "\\\"")
                                                       .Replace("\n", "\\n")
                                                       .Replace("\r", "\\r");
                    string script = $"window.loadFileContent(\"{escapedContent}\");";
                    //string script = $"monaco.editor.getModels()[0].setValue('{escapedContent}');";
                    //string script = $"window.loadFileContent('{escapedContent}');";
                    await WebView.CoreWebView2.ExecuteScriptAsync(script);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"打开文件失败: {ex.Message}");
                }
            }
            else
            {
                return;
            }

        }
    }
}
