using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

[assembly: AssemblyTitle("Cobble Crashers")]
[assembly: AssemblyProduct("Cobble Crashers Launcher")]
[assembly: AssemblyVersion("0.1.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.7.2")]

namespace CobbleCrashers
{
    static class Launcher
    {
        const string Instancia = "cobblecrashers";
        static readonly string Raiz = AppDomain.CurrentDomain.BaseDirectory;
        static readonly string Arquivos = Path.Combine(Raiz, "arquivos");
        static readonly string Prism = Path.Combine(Raiz, "prism");
        static readonly string Jogo = Path.Combine(Prism, "instances", Instancia, "minecraft");

        static Window janela;
        static bool ocupado;
        static T Achar<T>(string nome) where T : class { return (T)janela.FindName(nome); }

        [STAThread]
        static int Main(string[] args)
        {
            // Teste sem janela: instala os mods e sai (0 = deu certo).
            if (args.Contains("--so-instalar"))
            {
                try { Instalar((t, p) => { }); return 0; }
                catch (Exception e) { File.WriteAllText(Path.Combine(Raiz, "erro.txt"), e.ToString()); return 1; }
            }
            bool unico;
            using (new Mutex(true, "CobbleCrashersLauncher", out unico))
            {
                if (!unico) return 0;
                Abrir();
                new Application().Run(janela);
            }
            return 0;
        }

        static void Abrir()
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Janela.xaml")) janela = (Window)XamlReader.Load(s);
            var fontes = new Uri(Path.Combine(Arquivos, "fontes") + Path.DirectorySeparatorChar);
            janela.FontFamily = new FontFamily(fontes, "./#Jersey 20, Segoe UI");
            Achar<TextBlock>("Titulo").FontFamily = new FontFamily(fontes, "./#Jacquard 24, Georgia");
            Achar<ImageBrush>("Fundo").ImageSource = Imagem("fundo.jpg");
            Achar<Image>("Logo").Source = Imagem("logo-64.png");
            janela.Icon = Imagem("logo-64.png");

            janela.MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) janela.DragMove(); };
            janela.Closing += (s, e) =>
            {
                if (ocupado && MessageBox.Show(janela, "Os arquivos ainda estão sendo instalados. Fechar mesmo assim?", "Cobble Crashers", MessageBoxButton.YesNo) == MessageBoxResult.No) e.Cancel = true;
            };
            Achar<Button>("Fechar").Click += (s, e) => janela.Close();
            Achar<Button>("Minimizar").Click += (s, e) => janela.WindowState = WindowState.Minimized;
            Achar<Button>("Contas").Click += (s, e) => Tentar(() => AbrirPrism(""));
            Achar<Button>("Pasta").Click += (s, e) => Tentar(() => { Directory.CreateDirectory(Jogo); Process.Start("explorer.exe", "\"" + Jogo + "\""); });
            Achar<Button>("Jogar").Click += (s, e) => Jogar();
        }

        static ImageSource Imagem(string nome)
        {
            var b = new BitmapImage();
            b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.UriSource = new Uri(Path.Combine(Arquivos, nome)); b.EndInit();
            return b;
        }

        static void Jogar()
        {
            ocupado = true;
            Achar<Button>("Jogar").IsEnabled = false;
            var tarefa = new Thread(() =>
            {
                Exception erro = null;
                int ultimo = -1; string texto = null;
                try
                {
                    Instalar((t, p) =>
                    {
                        int agora = (int)(p * 200);
                        if (agora == ultimo && t == texto) return;
                        ultimo = agora; texto = t;
                        janela.Dispatcher.BeginInvoke((Action)(() => Mostrar(t + "…", p)));
                    });
                }
                catch (Exception e) { erro = e; }
                janela.Dispatcher.BeginInvoke((Action)(() =>
                {
                    ocupado = false;
                    Achar<Button>("Jogar").IsEnabled = true;
                    if (erro != null) { Mostrar(Explicar(erro), 0); return; }
                    if (!Tentar(() => AbrirPrism("--launch " + Instancia))) return;
                    Mostrar("Abrindo o jogo. Na primeira vez, entre com a sua conta e espere os downloads.", 1);
                    var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
                    t.Tick += (s, e) => { t.Stop(); janela.WindowState = WindowState.Minimized; };
                    t.Start();
                }));
            });
            tarefa.IsBackground = true;
            tarefa.Start();
        }

        static void Mostrar(string texto, double p)
        {
            Achar<TextBlock>("Estado").Text = texto;
            Achar<Border>("Barra").Width = Achar<Grid>("Trilho").ActualWidth * Math.Max(0, Math.Min(1, p));
        }

        static bool Tentar(Action a)
        {
            try { a(); return true; }
            catch (Exception e) { Mostrar(Explicar(e), 0); return false; }
        }

        static string Explicar(Exception e)
        {
            if (e is ErroPacote) return e.Message;
            if (e is WebException) return "Não deu para baixar os arquivos. Confira a internet e clique em Jogar de novo.";
            if (e is UnauthorizedAccessException || e is IOException) return "Não deu para gravar os arquivos. Feche o Minecraft e tente de novo. (" + e.Message + ")";
            return "Algo deu errado: " + e.Message;
        }

        static void Instalar(Action<string, double> avisar)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            new Pacote(Path.Combine(Arquivos, "pacote.mrpack"), Baixar).Sincronizar(Jogo, avisar);
        }

        static Stream Baixar(string url)
        {
            var r = (HttpWebRequest)WebRequest.Create(url);
            r.UserAgent = "CobbleCrashersLauncher/0.1";
            r.Timeout = r.ReadWriteTimeout = 30000;
            return r.GetResponse().GetResponseStream();
        }

        static void AbrirPrism(string args)
        {
            var exe = Path.Combine(Prism, "prismlauncher.exe");
            if (!File.Exists(exe)) throw new ErroPacote("Falta a pasta \"prism\". Extraia o launcher inteiro antes de abrir.");
            var i = new ProcessStartInfo(exe, args) { WorkingDirectory = Prism, UseShellExecute = false };
            i.EnvironmentVariables.Remove("PRISMLAUNCHER_DATA_DIR"); // usa sempre as contas desta pasta
            Process.Start(i);
        }
    }
}
