using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.Versioning;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

[assembly: AssemblyTitle(AstralLauncher.Config.Nome)]
[assembly: AssemblyProduct(AstralLauncher.Config.Nome)]
[assembly: AssemblyVersion(AstralLauncher.Config.Versao + ".0")]
[assembly: TargetFramework(".NETFramework,Version=v4.7.2")]

namespace AstralLauncher
{
    static class Launcher
    {
        static readonly string Raiz = AppDomain.CurrentDomain.BaseDirectory;
        static readonly string Arquivos = Path.Combine(Raiz, "arquivos");
        static readonly string Freesm = Path.Combine(Raiz, Config.PastaFreesm);
        static readonly string Jogo = Path.Combine(Freesm, "instances", Config.Instancia, "minecraft");
        static readonly string ArquivoPacoteMrpack = Path.Combine(Arquivos, "pacote.mrpack");
        static readonly string ArquivoPacoteZip = Path.Combine(Arquivos, "pacote.zip");
        static readonly string ArquivoNick = Path.Combine(Arquivos, "ultimo-nick.txt");
        static readonly string ListaLight = Path.Combine(Arquivos, "light.txt");
        static readonly string EscolhaLight = Path.Combine(Arquivos, "usar-light.txt");

        static Window janela;
        static bool ocupado, abrindo;
        static T Achar<T>(string nome) where T : class { return (T)janela.FindName(nome); }

        [STAThread]
        static int Main(string[] args)
        {
            if (args.Contains("--so-instalar"))
            {
                try { SincronizarPacote((t, p) => { }); return 0; }
                catch (Exception e) { File.WriteAllText(Path.Combine(Raiz, "erro.txt"), e.ToString()); return 1; }
            }
            if (args.Contains("--desinstalar")) { Desinstalar(); return 0; }
            if (args.Length == 2 && args[0] == "--apagar") { TerminarDesinstalacao(args[1]); return 0; }

            bool unico;
            using (new Mutex(true, "CobbleCrashersFreesm-" + Raiz.ToLowerInvariant().Replace('\\', '/'), out unico))
            {
                if (!unico) return 0;
                var app = new Application();
                Abrir();
                app.Run(janela);
            }
            return 0;
        }

        static void Desinstalar()
        {
            var pasta = Raiz.TrimEnd('\\');
            if (!Instalacao.EhNossa(pasta))
            {
                MessageBox.Show("Esta cópia não foi instalada pelo instalador. Para remover, basta apagar a pasta dela.", Config.Nome);
                return;
            }
            if (MessageBox.Show("Desinstalar o " + Config.Nome + "?\n\nIsto também apaga as contas, opções, mundos e mods salvos nesta pasta.",
                    Config.Nome, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            var copia = Path.Combine(Path.GetTempPath(), "CobbleCrashers-desinstalar-" + Guid.NewGuid().ToString("N") + ".exe");
            File.Copy(Assembly.GetExecutingAssembly().Location, copia);
            Process.Start(new ProcessStartInfo(copia, "--apagar \"" + pasta + "\"") { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
        }

        static void TerminarDesinstalacao(string pasta)
        {
            Thread.Sleep(1500);
            try
            {
                Instalacao.Apagar(pasta);
                Instalacao.Desregistrar(pasta);
                MessageBox.Show("O " + Config.Nome + " foi desinstalado.", Config.Nome);
            }
            catch (Exception e) { MessageBox.Show("Não foi possível desinstalar tudo: " + e.Message, Config.Nome); }
        }

        static void Abrir()
        {
            janela = Visual.Abrir("Janela.xaml", Arquivos);
            Achar<TextBlock>("Subtitulo").Text = Config.SubtituloModpack;

            var campoNick = Achar<TextBox>("Nick");
            if (File.Exists(ArquivoNick))
                campoNick.Text = File.ReadAllText(ArquivoNick, Encoding.UTF8).Trim();

            var light = Achar<CheckBox>("Light");
            light.IsChecked = File.Exists(EscolhaLight);
            RoutedEventHandler trocarLight = (s, e) => Tentar(() =>
            {
                bool sim = light.IsChecked == true;
                Directory.CreateDirectory(Arquivos);
                if (sim) File.WriteAllText(EscolhaLight, "Apague este arquivo para voltar à versão completa.");
                else if (File.Exists(EscolhaLight)) File.Delete(EscolhaLight);
                Mostrar(sim ? "Versão Light ativada: o mod Punchy será desativado para deixar o jogo mais leve."
                            : "Versão completa ativada: todos os mods do Cobble Crashers serão carregados.", 0);
            });
            light.Checked += trocarLight;
            light.Unchecked += trocarLight;

            janela.Closing += (s, e) =>
            {
                if (ocupado && MessageBox.Show(janela, "O modpack ainda está sendo preparado. Fechar mesmo assim?", Config.Nome, MessageBoxButton.YesNo) == MessageBoxResult.No)
                    e.Cancel = true;
            };

            Achar<Button>("Contas").Click += (s, e) => Tentar(() => AbrirFreesm(""));
            Achar<Button>("Pasta").Click += (s, e) => Tentar(() => { Directory.CreateDirectory(Jogo); Process.Start("explorer.exe", "\"" + Jogo + "\""); });
            Achar<Button>("Jogar").Click += (s, e) => Jogar();
        }

        static bool Aberto(string nome, Func<Process, bool> alem)
        {
            foreach (var p in Process.GetProcessesByName(nome))
                using (p)
                    try { if (p.MainModule.FileName.StartsWith(Raiz, StringComparison.OrdinalIgnoreCase) && alem(p)) return true; }
                    catch (System.ComponentModel.Win32Exception) { }
                    catch (InvalidOperationException) { }
            return false;
        }

        static bool JogoAberto(bool comJanela)
        {
            var nossos = new HashSet<int>();
            Aberto(Config.ProcessoFreesm, p => { nossos.Add(p.Id); return false; });
            foreach (var p in Process.GetProcessesByName("javaw"))
                using (p)
                    try { if (nossos.Contains(Pai(p)) && (!comJanela || p.MainWindowHandle != IntPtr.Zero)) return true; }
                    catch (System.ComponentModel.Win32Exception) { }
                    catch (InvalidOperationException) { }
            return false;
        }

        [System.Runtime.InteropServices.DllImport("ntdll.dll")]
        static extern int NtQueryInformationProcess(IntPtr processo, int classe, IntPtr[] info, int tamanho, IntPtr devolvido);
        static int Pai(Process p)
        {
            var info = new IntPtr[6];
            return NtQueryInformationProcess(p.Handle, 0, info, 6 * IntPtr.Size, IntPtr.Zero) == 0 ? (int)info[5].ToInt64() : 0;
        }

        static bool FreesmAberto { get { return Aberto(Config.ProcessoFreesm, p => true); } }
        static bool FreesmEscondido { get { return Aberto(Config.ProcessoFreesm, p => p.MainWindowHandle == IntPtr.Zero); } }

        static void Acompanhar()
        {
            var botao = Achar<Button>("Jogar");
            var campoNick = Achar<TextBox>("Nick");
            var light = Achar<CheckBox>("Light");
            bool viuJogo = false, minimizou = false;
            int semJogo = 0;
            var inicio = DateTime.UtcNow;
            abrindo = true;
            campoNick.IsEnabled = false;
            light.IsEnabled = false;
            botao.Content = "ABRINDO…";
            Mostrar("Abrindo o Cobble Crashers… Na primeira vez os downloads levam alguns minutos.", 1);

            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            t.Tick += (s, e) =>
            {
                if (JogoAberto(false))
                {
                    viuJogo = true;
                    semJogo = 0;
                    if (minimizou || !JogoAberto(true)) return;
                    minimizou = true;
                    botao.Content = "JOGANDO";
                    Mostrar("O jogo está aberto. Bom jogo!", 1);
                    janela.WindowState = WindowState.Minimized;
                    return;
                }
                if (!viuJogo && (FreesmAberto || DateTime.UtcNow - inicio < TimeSpan.FromSeconds(5))) return;
                if (viuJogo && !minimizou && FreesmAberto && ++semJogo < 10) return;
                t.Stop();
                abrindo = false;
                campoNick.IsEnabled = true;
                light.IsEnabled = true;
                botao.Content = "JOGAR";
                Mostrar("Pronto para jogar Cobble Crashers.", 0);
            };
            t.Start();
        }

        static void Jogar()
        {
            if (abrindo)
            {
                if (JogoAberto(false)) Mostrar("O jogo já está abrindo ou aberto. Aguarde a janela aparecer.", 1);
                else Tentar(() => { AbrirFreesm(""); Mostrar("Ainda preparando. O andamento está na janela do Freesm.", 1); });
                return;
            }
            if (JogoAberto(false) || FreesmEscondido) { Acompanhar(); return; }

            string nick;
            try { nick = Contas.ValidarNick(Achar<TextBox>("Nick").Text); }
            catch (ErroConta e) { Mostrar(e.Message, 0); return; }

            try
            {
                Directory.CreateDirectory(Arquivos);
                File.WriteAllText(ArquivoNick, nick, new UTF8Encoding(false));
            }
            catch (IOException) { }

            ocupado = true;
            Achar<Button>("Jogar").IsEnabled = false;
            Achar<TextBox>("Nick").IsEnabled = false;
            Achar<CheckBox>("Light").IsEnabled = false;

            var tarefa = new Thread(() =>
            {
                Exception erro = null;
                int ultimo = -1; string texto = null;
                try
                {
                    SincronizarPacote((t, p) =>
                    {
                        int agora = (int)(p * 200);
                        if (agora == ultimo && t == texto) return;
                        ultimo = agora; texto = t;
                        janela.Dispatcher.BeginInvoke((Action)(() => Mostrar(t + "…", p)));
                    });
                    if (nick.Length > 0)
                        Contas.GarantirOffline(Path.Combine(Freesm, "accounts.json"), nick);
                }
                catch (Exception e) { erro = e; }

                janela.Dispatcher.BeginInvoke((Action)(() =>
                {
                    ocupado = false;
                    Achar<Button>("Jogar").IsEnabled = true;
                    Achar<TextBox>("Nick").IsEnabled = true;
                    Achar<CheckBox>("Light").IsEnabled = true;
                    if (erro != null) { Mostrar(Explicar(erro), 0); return; }

                    // Não passar --offline: no Freesm, --offline bloqueia o download das bibliotecas do Minecraft/NeoForge.
                    // Com a conta do tipo "Offline" já garantida em accounts.json, --profile usa a conta offline E baixa as bibliotecas normalmente.
                    var args = "--launch \"" + Config.Instancia + "\"";
                    if (nick.Length > 0)
                        args += " --profile \"" + nick + "\"";
                    if (!Tentar(() => AbrirFreesm(args))) return;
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
            if (e is ErroPacote || e is ErroConta) return e.Message;
            if (e is WebException) return "Não foi possível baixar os arquivos do modpack. Verifique a internet e tente novamente.";
            if (e is UnauthorizedAccessException || e is IOException) return "Não foi possível gravar os arquivos. Feche o Minecraft e tente novamente. (" + e.Message + ")";
            return "Algo deu errado: " + e.Message;
        }

        static void SincronizarPacote(Action<string, double> avisar)
        {
            var pacote = File.Exists(ArquivoPacoteMrpack) ? ArquivoPacoteMrpack : File.Exists(ArquivoPacoteZip) ? ArquivoPacoteZip : null;
            if (pacote == null) return;
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var light = File.Exists(EscolhaLight) ? Pacote.LerLight(ListaLight) : null;
            new Pacote(pacote, Baixar).Sincronizar(Jogo, avisar, light);
        }

        static Stream Baixar(string url)
        {
            var r = (HttpWebRequest)WebRequest.Create(url);
            r.UserAgent = "CobbleCrashersLauncher/" + Config.Versao;
            r.Timeout = r.ReadWriteTimeout = 30000;
            return r.GetResponse().GetResponseStream();
        }

        static void GarantirAjustesFreesm()
        {
            // Impede o Freesm de perguntar sobre migração de dados antigos do Prism, PolyMC, MultiMC ou PineconeMC
            foreach (var antigo in new[] { "Prism Launcher", "PolyMC", "MultiMC", "PineconeMC" })
            {
                var marca = Path.Combine(Freesm, antigo + "_nomigrate.txt");
                if (!File.Exists(marca)) try { File.WriteAllText(marca, ""); } catch (IOException) { }
            }

            // Garante em instalações já existentes que o wizard de CurseForge fique desligado e o meta URL funcional seja usado
            var cfgPath = Path.Combine(Freesm, Config.ConfigFreesm);
            if (!File.Exists(cfgPath)) return;
            try
            {
                var linhas = File.ReadAllLines(cfgPath, Encoding.UTF8).ToList();
                bool mudou = false;
                var defaults = new Dictionary<string, string>
                {
                    { "FlameKeyShouldBeFetchedOnStartup", "false" },
                    { "IgnoreJavaWizard", "true" },
                    { "UseSystemLocale", "false" },
                    { "MetaURLOverride", "https://meta.prismlauncher.org/v1/" }
                };
                int idxGeneral = linhas.FindIndex(l => l.Trim() == "[General]");
                if (idxGeneral < 0) { linhas.Insert(0, "[General]"); idxGeneral = 0; mudou = true; }
                foreach (var kv in defaults)
                {
                    int idx = linhas.FindIndex(l => l.StartsWith(kv.Key + "=", StringComparison.OrdinalIgnoreCase));
                    if (idx < 0)
                    {
                        linhas.Insert(idxGeneral + 1, kv.Key + "=" + kv.Value);
                        mudou = true;
                    }
                    else if (kv.Key == "MetaURLOverride" && linhas[idx].Trim().Equals("MetaURLOverride=", StringComparison.OrdinalIgnoreCase))
                    {
                        linhas[idx] = kv.Key + "=" + kv.Value;
                        mudou = true;
                    }
                }
                if (mudou) File.WriteAllLines(cfgPath, linhas, new UTF8Encoding(false));
            }
            catch (IOException) { }
        }

        static void AbrirFreesm(string args)
        {
            var exe = Path.Combine(Freesm, Config.ExeFreesm);
            if (!File.Exists(exe))
                throw new ErroPacote("Falta o executável \"" + Config.ExeFreesm + "\" na pasta \"" + Config.PastaFreesm + "\".");
            GarantirAjustesFreesm();
            var i = new ProcessStartInfo(exe, args) { WorkingDirectory = Freesm, UseShellExecute = false };
            i.EnvironmentVariables.Remove(Config.EnvDataDirFreesm);
            Process.Start(i);
        }
    }
}
