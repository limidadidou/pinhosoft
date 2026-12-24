using System;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;

namespace TerminalBrowser
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    public class MainForm : Form
    {
        private WebView2 webView;
        private TextBox txtTerminal;
        private Panel topBar;

        public MainForm()
        {
            this.Text = "Chrismas game (pinhosoft limi productions)";
            this.Width = 1000;
            this.Height = 700;

            // Painel Superior (A barra do navegador em si)
            topBar = new Panel();
            topBar.Dock = DockStyle.Top;
            topBar.Height = 45;
            topBar.BackColor = Color.FromArgb(30, 30, 30);

            // Caixa de texto do Terminal
            txtTerminal = new TextBox();
            txtTerminal.Dock = DockStyle.Fill;
            txtTerminal.Font = new Font("Consolas", 11);
            txtTerminal.BackColor = Color.FromArgb(45, 45, 48);
            txtTerminal.ForeColor = Color.LimeGreen;
            txtTerminal.BorderStyle = BorderStyle.FixedSingle;
            txtTerminal.KeyDown += TxtTerminal_KeyDown;

            topBar.Controls.Add(txtTerminal);
            this.Controls.Add(topBar);

            // Controlo WebView2
            webView = new WebView2();
            webView.Dock = DockStyle.Fill;
            this.Controls.Add(webView);

            topBar.BringToFront();

            InitializeWebViewAsync();
        }

        private async void InitializeWebViewAsync()
        {
            // 1. Cria as opções do ambiente
            var options = new CoreWebView2EnvironmentOptions();
            // 2. Adiciona argumentos do Chromium para desativar certas políticas de segurança
            options.AdditionalBrowserArguments = "--disable-web-security --allow-file-access-from-files --unsafely-treat-insecure-origin-as-secure=*";
            // 3. Inicializa o ambiente com as opções e depois associa ao WebView2
            var env = await CoreWebView2Environment.CreateAsync(null, null, options);
            await webView.EnsureCoreWebView2Async(env);
            webView.CoreWebView2.Navigate("https://gd.games/games/c63328aa-e816-471f-b22c-4bd28cb08653");
        }

        private async void TxtTerminal_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                string cmd = txtTerminal.Text.Trim();
                txtTerminal.Clear();

                if (string.IsNullOrEmpty(cmd)) return;

                int spaceIndex = cmd.IndexOf(' ');
                string action = spaceIndex == -1 ? cmd.ToLower() : cmd.Substring(0, spaceIndex).ToLower();
                string arg = spaceIndex == -1 ? string.Empty : cmd.Substring(spaceIndex + 1).Trim();

                switch (action)
                {
                    case "open":
                        if (!string.IsNullOrEmpty(arg))
                        {
                            string targetUrl = arg.StartsWith("http") ? arg : "https://" + arg;
                            webView.CoreWebView2.Navigate(targetUrl);
                        }
                        break;

                    case "background":
                        // Altera a cor de fundo DA BARRA DO NAVEGADOR nativamente em C#
                        try
                        {
                            topBar.BackColor = ColorTranslator.FromHtml(arg);
                        }
                        catch
                        {
                            MessageBox.Show("Cor inválida! Use nomes (ex: red) ou hex (#FF0000).");
                        }
                        break;

                    case "type":
                        if (!string.IsNullOrEmpty(arg))
                        {
                            await webView.CoreWebView2.ExecuteScriptAsync(arg);
                        }
                        break;

                    case "click":
                        if (!string.IsNullOrEmpty(arg))
                        {
                            string js = string.Format("var el = document.getElementById('{0}'); if(el) el.click();", arg);
                            await webView.CoreWebView2.ExecuteScriptAsync(js);
                        }
                        break;

                    case "coding":
                        string html = await webView.CoreWebView2.ExecuteScriptAsync("document.documentElement.outerHTML");
                        MessageBox.Show(html.Length > 500 ? html.Substring(0, 500) + "..." : html, "Código HTML da Página");
                        break;
                    case "superbackground":
                        // Altera a cor de fundo DO NAVEGADOR nativamente em C#
                        try
                        {
                            await webView.CoreWebView2.ExecuteScriptAsync("document.body.style.background=" + arg);
                        }
                        catch
                        {
                            MessageBox.Show("Cor inválida! Use nomes (ex: red) ou hex (#FF0000).");
                        }
                        break;
                    case "ohgoog":
                        string doodleScript = @"
                            var existingImg = document.getElementById('terminal-doodle-bg');
                            if (!existingImg) {
                                var img = document.createElement('img');
                                img.id = 'terminal-doodle-bg';
                                img.src = 'https://www.google.com/logos/doodles/2026/seasonal-holidays-2026-6753651837111024.2-law.gif';
                                img.style.position = 'fixed';
                                img.style.top = '0';
                                img.style.left = '0';
                                img.style.width = '100vw';
                                img.style.height = '100vh';
                                img.style.zIndex = '999999';
                                img.style.objectFit = 'cover';
                                img.style.pointerEvents = 'none';
                                document.body.appendChild(img);
                            }
                        ";
                        await webView.CoreWebView2.ExecuteScriptAsync(doodleScript);
                        break;
                    case "ohbackgoog":
                        await webView.CoreWebView2.ExecuteScriptAsync("document.body.style.backgroundImage = \"url('https://www.google.com/logos/doodles/2026/seasonal-holidays-2026-6753651837111024.2-law.gif')\"");
                        break;
                    case "ohdelgoog":
                        await webView.CoreWebView2.ExecuteScriptAsync("document.getElementById(\"terminal-doodle-bg\").remove()");
                        break;
                    case "wallpaper":
                        await webView.CoreWebView2.ExecuteScriptAsync("document.body.style.backgroundImage = \"url('https://th.bing.com/th/id/OIGP.1d4D.c_ybHP2gVs9.rKZ?pid=ImgGn&adlt=strict')\"");
                        break;
                    default:
                        MessageBox.Show("Comando desconhecido. Use: open, background, type, click, coding, superbackground, wallpaper");
                        break;
                }
            }
        }
    }
}