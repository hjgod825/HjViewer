using System;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Diagnostics;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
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
                try
                {
                    using var doc = JsonDocument.Parse(args.WebMessageAsJson);
                    var root = doc.RootElement;
                    if (!root.TryGetProperty("type", out var typeProp)) return;

                    string? type = typeProp.GetString();
                    if (type == "ready")
                    {
                        if (!_initialFileSent && !string.IsNullOrWhiteSpace(_initialFilePath))
                        {
                            _initialFileSent = true;
                            SendFileToWebView(_initialFilePath);
                        }
                    }
                    else if (type == "openFile")
                    {
                        string name = root.TryGetProperty("name", out var nameProp)
                            ? nameProp.GetString() ?? "document.epub"
                            : "document.epub";
                        if (!root.TryGetProperty("base64", out var base64Prop)) return;
                        byte[] bytes = Convert.FromBase64String(base64Prop.GetString() ?? "");
                        SendBytesToWebView(name, bytes);
                    }
                    else if (type == "geminiRequest")
                    {
                        if (!root.TryGetProperty("id", out var idProp)) return;
                        if (!root.TryGetProperty("url", out var urlProp)) return;
                        if (!root.TryGetProperty("key", out var keyProp)) return;
                        if (!root.TryGetProperty("body", out var bodyProp)) return;
                        _ = HandleGeminiRequestAsync(
                            idProp.GetString() ?? "",
                            urlProp.GetString() ?? "",
                            keyProp.GetString() ?? "",
                            bodyProp.GetRawText());
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        $"파일을 여는 중 오류가 발생했습니다.\n\n{ex.Message}",
                        "HJ 뷰어 오류",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
            };

            _webView.Source = new Uri("https://hjviewer.local/index.html");
            _ = CheckForUpdatesAsync();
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

    private async Task CheckForUpdatesAsync()
    {
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("HJViewer-Updater");
            using var response = await client.GetAsync("https://api.github.com/repos/hjgod825/HjViewer/releases/latest");
            if (!response.IsSuccessStatusCode) return;

            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            string? tag = document.RootElement.TryGetProperty("tag_name", out var tagElement)
                ? tagElement.GetString()
                : null;
            if (string.IsNullOrWhiteSpace(tag) || !Version.TryParse(tag.TrimStart('v'), out var latestVersion)) return;

            var currentVersion = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
            if (currentVersion == null || latestVersion <= new Version(currentVersion.Major, currentVersion.Minor, currentVersion.Build)) return;

            var dialogResult = MessageBox.Show(
                $"새 버전 {tag}이 있습니다. 지금 업데이트할까요?",
                "HJ 뷰어 업데이트",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Information);
            if (dialogResult != DialogResult.Yes) return;

            if (!document.RootElement.TryGetProperty("assets", out var assets)) return;
            string? downloadUrl = null;
            foreach (var asset in assets.EnumerateArray())
            {
                string? name = asset.TryGetProperty("name", out var nameElement)
                    ? nameElement.GetString()
                    : null;
                if (!string.IsNullOrWhiteSpace(name) && name.EndsWith("-win-x64.exe", StringComparison.OrdinalIgnoreCase))
                {
                    downloadUrl = asset.TryGetProperty("browser_download_url", out var urlElement)
                        ? urlElement.GetString()
                        : null;
                    break;
                }
            }
            if (string.IsNullOrWhiteSpace(downloadUrl)) return;

            string currentPath = Environment.ProcessPath ?? Application.ExecutablePath;
            string newPath = Path.Combine(Path.GetTempPath(), "HJViewer.update.exe");
            await using var download = await client.GetStreamAsync(downloadUrl);
            await using var file = File.Create(newPath);
            await download.CopyToAsync(file);
            await file.DisposeAsync();

            string escapedOld = currentPath.Replace("'", "''");
            string escapedNew = newPath.Replace("'", "''");
            var updater = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                UseShellExecute = false,
                CreateNoWindow = true,
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -Command \"Wait-Process -Id {Environment.ProcessId}; Move-Item -LiteralPath '{escapedNew}' -Destination '{escapedOld}' -Force; Start-Process -FilePath '{escapedOld}'\""
            };
            Process.Start(updater);
            Close();
        }
        catch
        {
            // 네트워크 오류나 업데이트 서버 오류는 앱 사용을 막지 않는다.
        }
    }

    private async Task HandleGeminiRequestAsync(string id, string url, string key, string body)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(key))
                throw new ArgumentException("Gemini 요청 정보가 올바르지 않습니다.");
            if (!Uri.TryCreate(url, UriKind.Absolute, out var endpoint) ||
                endpoint.Scheme != Uri.UriSchemeHttps ||
                !endpoint.Host.Equals("generativelanguage.googleapis.com", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Gemini 요청 주소가 올바르지 않습니다.");

            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(120) };
            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Headers.Add("x-goog-api-key", key);
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
            using var response = await client.SendAsync(request);
            string responseBody = await response.Content.ReadAsStringAsync();
            var payload = new
            {
                type = "geminiResponse",
                id,
                ok = response.IsSuccessStatusCode,
                status = (int)response.StatusCode,
                body = responseBody
            };
            _webView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(payload));
        }
        catch (Exception ex)
        {
            var payload = new
            {
                type = "geminiResponse",
                id,
                ok = false,
                status = 0,
                body = JsonSerializer.Serialize(new
                {
                    error = new { message = ex.Message }
                })
            };
            _webView.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(payload));
        }
    }

    private void SendFileToWebView(string filePath)
    {
        if (!File.Exists(filePath)) return;

        try
        {
            SendBytesToWebView(Path.GetFileName(filePath), File.ReadAllBytes(filePath));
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

    private void SendBytesToWebView(string name, byte[] bytes)
    {
        string extension = Path.GetExtension(name).ToLowerInvariant();
        byte[] sentBytes = extension == ".epub"
            ? Encoding.UTF8.GetBytes(ExtractEpubText(bytes))
            : bytes;

        var payload = new
        {
            type = "openFile",
            name,
            size = sentBytes.Length,
            base64 = Convert.ToBase64String(sentBytes)
        };
        string json = JsonSerializer.Serialize(payload);
        _webView.CoreWebView2.PostWebMessageAsJson(json);
    }

    private static string ExtractEpubText(byte[] epubBytes)
    {
        using var stream = new MemoryStream(epubBytes, false);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);

        string? opfPath = null;
        var container = FindEntry(archive, "META-INF/container.xml");
        if (container != null)
        {
            using var containerStream = container.Open();
            var containerDoc = XDocument.Load(containerStream);
            opfPath = containerDoc.Descendants()
                .FirstOrDefault(element => element.Name.LocalName == "rootfile")?
                .Attribute("full-path")?.Value;
        }

        var chapters = new List<string>();
        if (!string.IsNullOrWhiteSpace(opfPath))
        {
            var opf = FindEntry(archive, opfPath);
            if (opf != null)
            {
                using var opfStream = opf.Open();
                var opfDoc = XDocument.Load(opfStream);

                var manifest = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var item in opfDoc.Descendants().Where(element => element.Name.LocalName == "item"))
                {
                    string? id = item.Attribute("id")?.Value;
                    string? href = item.Attribute("href")?.Value;
                    if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(href))
                        manifest[id] = href;
                }

                string opfDirectory = NormalizeZipPath(Path.GetDirectoryName(opfPath.Replace('/', '\\'))?.Replace('\\', '/') ?? "");
                var itemrefs = opfDoc.Descendants()
                    .Where(element => element.Name.LocalName == "itemref")
                    .Select(element => element.Attribute("idref")?.Value)
                    .Where(idref => !string.IsNullOrWhiteSpace(idref));

                foreach (string? idref in itemrefs)
                {
                    if (!manifest.TryGetValue(idref!, out string? href) || string.IsNullOrWhiteSpace(href)) continue;
                    string chapterPath = ResolveZipPath(opfDirectory, href.Split('#')[0]);
                    var chapterEntry = FindEntry(archive, chapterPath);
                    if (chapterEntry != null)
                    {
                        using var reader = new StreamReader(chapterEntry.Open(), Encoding.UTF8, true);
                        chapters.Add(HtmlToText(reader.ReadToEnd()));
                    }
                }
            }
        }

        if (chapters.Count == 0)
        {
            foreach (var entry in archive.Entries)
            {
                string lowerName = entry.FullName.ToLowerInvariant();
                if (!lowerName.EndsWith(".xhtml") && !lowerName.EndsWith(".html") && !lowerName.EndsWith(".htm")) continue;
                using var reader = new StreamReader(entry.Open(), Encoding.UTF8, true);
                chapters.Add(HtmlToText(reader.ReadToEnd()));
            }
        }

        string text = string.Join("\n\n", chapters.Where(chapter => !string.IsNullOrWhiteSpace(chapter)).Select(chapter => chapter.Trim()));
        return string.IsNullOrWhiteSpace(text) ? "EPUB 본문을 찾을 수 없습니다." : text;
    }

    private static ZipArchiveEntry? FindEntry(ZipArchive archive, string path)
    {
        string normalized = NormalizeZipPath(path);
        return archive.Entries.FirstOrDefault(entry =>
            NormalizeZipPath(entry.FullName).Equals(normalized, StringComparison.OrdinalIgnoreCase));
    }

    private static string NormalizeZipPath(string path)
    {
        return path.Replace('\\', '/').TrimStart('/');
    }

    private static string ResolveZipPath(string baseDirectory, string href)
    {
        href = Uri.UnescapeDataString(href.Replace('\\', '/'));
        string combined = string.IsNullOrWhiteSpace(baseDirectory)
            ? href
            : $"{baseDirectory}/{href}";

        var parts = new Stack<string>();
        foreach (string part in combined.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == ".") continue;
            if (part == "..")
            {
                if (parts.Count > 0) parts.Pop();
                continue;
            }
            parts.Push(part);
        }

        return string.Join("/", parts.Reverse());
    }

    private static string HtmlToText(string html)
    {
        html = Regex.Replace(html, "(?is)<(script|style).*?>.*?</\\1>", " ");
        html = Regex.Replace(html, "(?i)<(br|/p|/div|/h[1-6]|/li|/tr|/section|/article)\\b[^>]*>", "\n");
        html = Regex.Replace(html, "(?is)<[^>]+>", " ");
        string text = WebUtility.HtmlDecode(html);
        text = text.Replace("\r\n", "\n").Replace('\r', '\n');
        text = Regex.Replace(text, "[\\t ]+", " ");
        text = Regex.Replace(text, " *\n *", "\n");
        text = Regex.Replace(text, "\n{3,}", "\n\n");
        return text.Trim();
    }
}
