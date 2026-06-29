using System.Diagnostics;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace OmniSharpServer
{
    public class Program
    {
        private static Process? _omnisharpProcess;
        private static WebSocket? _webSocket;
        private static readonly int Port = 3000;
        private static readonly string OmniSharpPath = @"C:\Users\XINIC\Downloads\Omnisharp\OmniSharp.exe";
        private static readonly string WorkspacePath = @"D:\ZYC\VSDevelope\WinUI_TDD\MonacoTest\bin\x64\Debug\net8.0-windows10.0.19041.0\win-x64";
        private static readonly StringBuilder _messageBuffer = new StringBuilder();
        private static bool _isInitialized = false;

        public static async Task Main(string[] args)
        {
            Console.WriteLine($"Starting C# Language Server Proxy on ws://localhost:{Port}");
            await StartWebSocketServer();
        }

        private static async Task StartWebSocketServer()
        {
            var listener = new HttpListener();
            listener.Prefixes.Add($"http://localhost:{Port}/");
            listener.Start();
            Console.WriteLine($"WebSocket server listening on ws://localhost:{Port}");

            while (true)
            {
                try
                {
                    var context = await listener.GetContextAsync();
                    if (context.Request.IsWebSocketRequest)
                    {
                        Console.WriteLine("WebSocket connection request received");
                        var webSocketContext = await context.AcceptWebSocketAsync(null);
                        _webSocket = webSocketContext.WebSocket;
                        _isInitialized = false;

                        // 启动OmniSharp进程
                        StartOmniSharp();

                        // 开始处理双向通信
                        await HandleWebSocketCommunication();
                    }
                    else
                    {
                        context.Response.StatusCode = 400;
                        context.Response.Close();
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error: {ex.Message}");
                }
            }
        }

        private static void StartOmniSharp()
        {
            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = OmniSharpPath,
                    Arguments = $"--languageserver -s \"{WorkspacePath}\"",
                    UseShellExecute = false,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };

                _omnisharpProcess = new Process { StartInfo = startInfo };
                _omnisharpProcess.OutputDataReceived += OnOmniSharpOutput;
                _omnisharpProcess.ErrorDataReceived += OnOmniSharpError;

                _omnisharpProcess.Start();
                _omnisharpProcess.BeginOutputReadLine();
                _omnisharpProcess.BeginErrorReadLine();

                Console.WriteLine($"OmniSharp started with PID: {_omnisharpProcess.Id}");

                // 等待一小段时间让 OmniSharp 完全启动
                Task.Delay(500).ContinueWith(_ => SendInitializationMessage());
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to start OmniSharp: {ex.Message}");
                throw;
            }
        }

        private static async Task HandleWebSocketCommunication()
        {
            var buffer = new byte[4096];
            var messageBuilder = new StringBuilder();

            try
            {
                while (_webSocket != null && _webSocket.State == WebSocketState.Open)
                {
                    var result = await _webSocket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);

                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        Console.WriteLine("WebSocket connection closed by client");
                        await _webSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closed by client", CancellationToken.None);
                        break;
                    }

                    if (result.MessageType == WebSocketMessageType.Text)
                    {
                        var message = Encoding.UTF8.GetString(buffer, 0, result.Count);
                        Console.WriteLine($"Received from WebView2: {message}");

                        // 转发消息到OmniSharp（保持LSP格式，包含Content-Length头）
                        if (_omnisharpProcess != null && !_omnisharpProcess.HasExited)
                        {
                            // 直接转发原始消息，保持格式
                            await _omnisharpProcess.StandardInput.WriteAsync(message);
                            await _omnisharpProcess.StandardInput.FlushAsync();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"WebSocket communication error: {ex.Message}");
            }
            finally
            {
                await CleanupAsync();
            }
        }

        private static void OnOmniSharpOutput(object sender, DataReceivedEventArgs e)
        {
            if (e.Data == null)
                return;

            Console.WriteLine($"OmniSharp Output: {e.Data}");

            // 检测初始化完成
            if (e.Data.Contains("\"method\":\"initialized\"") || e.Data.Contains("\"id\":1,\"result\""))
            {
                _isInitialized = true;
                Console.WriteLine("OmniSharp initialization completed");
            }

            // 转发消息到WebView2
            if (_webSocket != null && _webSocket.State == WebSocketState.Open)
            {
                try
                {
                    var bytes = Encoding.UTF8.GetBytes(e.Data);
                    _webSocket.SendAsync(new ArraySegment<byte>(bytes),
                        WebSocketMessageType.Text,
                        true,
                        CancellationToken.None)
                        .GetAwaiter().GetResult();
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error sending to WebView2: {ex.Message}");
                }
            }
        }

        private static void OnOmniSharpError(object sender, DataReceivedEventArgs e)
        {
            if (e.Data != null)
            {
                Console.WriteLine($"OmniSharp Error: {e.Data}");
            }
        }

        private static void SendInitializationMessage()
        {
            var initMessage = new
            {
                jsonrpc = "2.0",
                id = 1,
                method = "initialize",
                @params = new
                {
                    processId = Process.GetCurrentProcess().Id,
                    rootUri = $"file:///{WorkspacePath.Replace("\\", "/")}",
                    rootPath = WorkspacePath,
                    capabilities = new
                    {
                        workspace = new
                        {
                            applyEdit = true,
                            workspaceEdit = new
                            {
                                documentChanges = true
                            }
                        },
                        textDocument = new
                        {
                            completion = new
                            {
                                completionItem = new
                                {
                                    snippetSupport = true,
                                    commitCharactersSupport = true
                                }
                            },
                            hover = new
                            {
                                contentFormat = new[] { "plaintext", "markdown" }
                            },
                            signatureHelp = new
                            {
                                signatureInformation = new
                                {
                                    parameterInformation = new
                                    {
                                        labelOffsetSupport = true
                                    }
                                }
                            }
                        },
                        window = new
                        {
                            workDoneProgress = true
                        }
                    }
                }
            };

            var json = JsonSerializer.Serialize(initMessage);
            var contentLength = Encoding.UTF8.GetByteCount(json);
            var lspMessage = $"Content-Length: {contentLength}\r\n\r\n{json}";

            if (_omnisharpProcess != null && !_omnisharpProcess.HasExited)
            {
                _omnisharpProcess.StandardInput.Write(lspMessage);
                _omnisharpProcess.StandardInput.Flush();
                Console.WriteLine($"Initialization message sent: {lspMessage}");
            }
        }

        private static async Task CleanupAsync()
        {
            try
            {
                if (_webSocket != null && _webSocket.State == WebSocketState.Open)
                {
                    await _webSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Server shutting down", CancellationToken.None);
                    _webSocket.Dispose();
                }

                if (_omnisharpProcess != null && !_omnisharpProcess.HasExited)
                {
                    Console.WriteLine("Terminating OmniSharp process...");
                    _omnisharpProcess.Kill();
                    _omnisharpProcess.WaitForExit(3000);
                    _omnisharpProcess.Dispose();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Cleanup error: {ex.Message}");
            }
        }
    }
}