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
using System.Windows.Threading;

[assembly: AssemblyTitle("Cobble Crashers")]
[assembly: AssemblyProduct("Cobble Crashers Launcher")]
[assembly: AssemblyVersion("0.4.0.0")]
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

        static readonly string ListaLight = Path.Combine(Arquivos, "light.txt");
        static readonly string EscolhaLight = Path.Combine(Arquivos, "usar-light.txt"); // existe = o jogador marcou a light

        static Window janela;
        static bool ocupado, abrindo;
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
            if (args.Contains("--desinstalar")) { Desinstalar(); return 0; }
            if (args.Length == 2 && args[0] == "--apagar") { TerminarDesinstalacao(args[1]); return 0; }
            bool unico;
            using (new Mutex(true, "CobbleCrashersLauncher-" + Raiz.ToLowerInvariant().Replace('\\', '/'), out unico))
            {
                if (!unico) return 0;
                var app = new Application();
                Abrir();
                app.Run(janela);
            }
            return 0;
        }

        /// <summary>Um programa não consegue apagar a si mesmo: uma cópia temporária termina o serviço.</summary>
        static void Desinstalar()
        {
            var pasta = Raiz.TrimEnd('\\');
            if (!Instalacao.EhNossa(pasta)) { MessageBox.Show("Esta cópia não foi instalada. Para tirar, basta apagar a pasta dela.", "Cobble Crashers"); return; }
            if (MessageBox.Show("Desinstalar o Cobble Crashers?\n\nIsto também apaga deste launcher o login, as opções, as capturas de tela, os mundos e os mods que você adicionou.",
                    "Cobble Crashers", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            var copia = Path.Combine(Path.GetTempPath(), "CobbleCrashers-desinstalar-" + Guid.NewGuid().ToString("N") + ".exe");
            File.Copy(Assembly.GetExecutingAssembly().Location, copia);
            Process.Start(new ProcessStartInfo(copia, "--apagar \"" + pasta + "\"") { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
        }

        static void TerminarDesinstalacao(string pasta)
        {
            Thread.Sleep(1500); // espera o launcher original fechar
            try
            {
                Instalacao.Apagar(pasta);
                Instalacao.Desregistrar(pasta);
                MessageBox.Show("O Cobble Crashers foi desinstalado.", "Cobble Crashers");
            }
            catch (Exception e) { MessageBox.Show("Não deu para desinstalar tudo. " + e.Message, "Cobble Crashers"); }
        }

        static void Abrir()
        {
            janela = Visual.Abrir("Janela.xaml", Arquivos);
            janela.Closing += (s, e) =>
            {
                if (ocupado && MessageBox.Show(janela, "Os arquivos ainda estão sendo instalados. Fechar mesmo assim?", "Cobble Crashers", MessageBoxButton.YesNo) == MessageBoxResult.No) e.Cancel = true;
            };
            Achar<Button>("Contas").Click += (s, e) => Tentar(() => AbrirPrism(""));
            Achar<Button>("Pasta").Click += (s, e) => Tentar(() => { Directory.CreateDirectory(Jogo); Process.Start("explorer.exe", "\"" + Jogo + "\""); });
            var light = Achar<CheckBox>("Light");
            light.IsChecked = File.Exists(EscolhaLight);
            RoutedEventHandler trocar = (s, e) => Tentar(() =>
            {
                bool sim = light.IsChecked == true;
                if (sim) File.WriteAllText(EscolhaLight, "Apague este arquivo para voltar à versão completa."); else File.Delete(EscolhaLight);
                Mostrar(sim ? "Versão light: sem os mods visuais, mais leve para o computador." : "Versão completa, com todos os mods.", 0);
            });
            light.Checked += trocar; light.Unchecked += trocar;
            Achar<Button>("Jogar").Click += (s, e) => Jogar();
        }

        /// <summary>Algum programa desta pasta (e não de outro Prism) com este nome está aberto?</summary>
        static bool Aberto(string nome, Func<Process, bool> alem)
        {
            foreach (var p in Process.GetProcessesByName(nome))
                using (p)
                    try { if (p.MainModule.FileName.StartsWith(Raiz, StringComparison.OrdinalIgnoreCase) && alem(p)) return true; }
                    catch (System.ComponentModel.Win32Exception) { }
                    catch (InvalidOperationException) { } // fechou agora
            return false;
        }
        
        /// <summary>O jogo pode usar um Java de fora desta pasta: o que o identifica é ter sido aberto pelo nosso Prism.</summary>
        static bool JogoAberto(bool comJanela)
        {
            var nossos = new System.Collections.Generic.HashSet<int>();
            Aberto("prismlauncher", p => { nossos.Add(p.Id); return false; });
            foreach (var p in Process.GetProcessesByName("javaw"))
                using (p)
                    try { if (nossos.Contains(Pai(p)) && (!comJanela || p.MainWindowHandle != IntPtr.Zero)) return true; }
                    catch (System.ComponentModel.Win32Exception) { }
                    catch (InvalidOperationException) { } // fechou agora
            return false;
        }

        [System.Runtime.InteropServices.DllImport("ntdll.dll")]
        static extern int NtQueryInformationProcess(IntPtr processo, int classe, IntPtr[] info, int tamanho, IntPtr devolvido);
        static int Pai(Process p)
        {
            var info = new IntPtr[6]; // PROCESS_BASIC_INFORMATION; o último campo é o processo que o abriu
            return NtQueryInformationProcess(p.Handle, 0, info, 6 * IntPtr.Size, IntPtr.Zero) == 0 ? (int)info[5].ToInt64() : 0;
        }

        static bool PrismAberto { get { return Aberto("prismlauncher", p => true); } }
        static bool PrismEscondido { get { return Aberto("prismlauncher", p => p.MainWindowHandle == IntPtr.Zero); } }

        /// <summary>
        /// Segue o jogo desde o clique até fechar. Enquanto isso o botão não pede para abrir de novo:
        /// um segundo pedido faz o Prism mostrar a janela de console.
        /// </summary>
        static void Acompanhar()
        {
            var botao = Achar<Button>("Jogar");
            bool viuJogo = false, minimizou = false;
            int semJogo = 0;
            var inicio = DateTime.UtcNow;
            abrindo = true;
            Achar<CheckBox>("Light").IsEnabled = false;
            botao.Content = "Abrindo…";
            Mostrar("Abrindo o jogo. Na primeira vez os downloads demoram alguns minutos.", 1);
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            t.Tick += (s, e) =>
            {
                if (JogoAberto(false))
                {
                    viuJogo = true;
                    semJogo = 0;
                    if (minimizou || !JogoAberto(true)) return;
                    minimizou = true;
                    botao.Content = "Jogando";
                    Mostrar("O jogo está aberto. Bom jogo!", 1);
                    janela.WindowState = WindowState.Minimized;
                    return;
                }
                // Sem jogo: ainda baixando, ou já acabou (jogo fechado, login cancelado)?
                if (!viuJogo && (PrismAberto || DateTime.UtcNow - inicio < TimeSpan.FromSeconds(5))) return;
                // O Prism abre um Java rápido só para conferir a versão, antes do jogo: espera um pouco antes de concluir.
                if (viuJogo && !minimizou && PrismAberto && ++semJogo < 10) return;
                t.Stop();
                abrindo = false;
                Achar<CheckBox>("Light").IsEnabled = true;
                botao.Content = "Jogar";
                Mostrar("Pronto para jogar.", 0);
            };
            t.Start();
        }

        static void Jogar()
        {
            if (abrindo)
            {
                if (JogoAberto(false)) Mostrar("O jogo já está abrindo ou aberto. Espere a janela aparecer.", 1);
                else Tentar(() => { AbrirPrism(""); Mostrar("Ainda preparando. O andamento está na janela do Prism.", 1); });
                return;
            }
            if (JogoAberto(false) || PrismEscondido) { Acompanhar(); return; } // o launcher foi reaberto com o jogo em andamento
            ocupado = true;
            Achar<Button>("Jogar").IsEnabled = false;
            Achar<CheckBox>("Light").IsEnabled = false;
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
                    Achar<CheckBox>("Light").IsEnabled = true;
                    if (erro != null) { Mostrar(Explicar(erro), 0); return; }
                    if (!Tentar(() => AbrirPrism("--launch " + Instancia))) return;
                    Acompanhar();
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
            new Pacote(Path.Combine(Arquivos, "pacote.mrpack"), Baixar).Sincronizar(Jogo, avisar, File.Exists(EscolhaLight) ? Pacote.LerLight(ListaLight) : null);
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
