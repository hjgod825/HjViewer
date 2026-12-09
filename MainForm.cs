using System;
using System.Drawing;
using System.IO;
using System.Text.Json;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace HJViewer;

public sealed class MainForm : Form
{
    private readonly WebView2 _webView;
    private readonly string? _initialFilePath;
    private bool _initialFileSent;

    public MainForm(string? initialFilePath)
    {
        _initialFilePath = initialFilePath;

        Text = "HJ 뷰어";
        Width = 1280;
        Height = 840;
        MinimumSize = new Size(480, 360);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(30, 32, 35);

        _webView = new WebView2
        {
            Dock = DockStyle.Fill,
            DefaultBackgroundColor = Color.FromArgb(30, 32, 35)
        };
        Controls.Add(_webView);

        Load += MainForm_Load;
    }

    private async void MainForm_Load(object? sender, EventArgs e)
    {
        try
        {
            string userDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "HJViewer");
            Directory.CreateDirectory(userDataFolder);

            var env = await CoreWebView2Environment.CreateAsync(null, userDataFolder);
            await _webView.EnsureCoreWebView2Async(env);

            string wwwroot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
            _webView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                "hjviewer.local",
                wwwroot,
                CoreWebView2HostResourceAccessKind.Allow);

            _webView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
            _webView.CoreWebView2.Settings.AreDevToolsEnabled = true;
            _webView.CoreWebView2.Settings.IsStatusBarEnabled = false;

            _webView.CoreWebView2.DocumentTitleChanged += (_, _) =>
            {
                if (!string.IsNullOrWhiteSpace(_webView.CoreWebView2.DocumentTitle))
                {
                    Text = _webView.CoreWebView2.DocumentTitle;
                }
            };

            _webView.CoreWebView2.WebMessageReceived += (_, args) =>
            {
                if (_initialFileSent || string.IsNullOrWhiteSpace(_initialFilePath))
                    return;

                try
                {
                    using var doc = JsonDocument.Parse(args.WebMessageAsJson);
                    if (doc.RootElement.TryGetProperty("type", out var typeProp) &&
                        typeProp.GetString() == "ready")
                    {
                        _initialFileSent = true;
                        SendFileToWebView(_initialFilePath);
                    }
                }
                catch
                {
                    // 무시
                }
            };

            _webView.Source = new Uri("https://hjviewer.local/index.html");
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"WebView2 초기화에 실패했습니다.\n\n{ex.Message}",
                "HJ 뷰어 오류",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void SendFileToWebView(string filePath)
    {
        if (!File.Exists(filePath)) return;

        try
        {
            byte[] bytes = File.ReadAllBytes(filePath);
            var payload = new
            {
                type = "openFile",
                name = Path.GetFileName(filePath),
                size = bytes.Length,
                base64 = Convert.ToBase64String(bytes)
            };
            string json = JsonSerializer.Serialize(payload);
            _webView.CoreWebView2.PostWebMessageAsJson(json);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"파일을 여는 중 오류가 발생했습니다.\n\n{ex.Message}",
                "HJ 뷰어 오류",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }
}
