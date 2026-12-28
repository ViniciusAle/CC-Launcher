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
        static readonly string CfgFreesm = Path.Combine(Freesm, Config.ConfigFreesm);
        static readonly string CfgInstancia = Path.Combine(Freesm, "instances", Config.Instancia, "instance.cfg");
        static readonly string Jogo = Path.Combine(Freesm, "instances", Config.Instancia, "minecraft");
        static readonly string ArquivoPacoteMrpack = Path.Combine(Arquivos, "pacote.mrpack");
        static readonly string ArquivoPacoteZip = Path.Combine(Arquivos, "pacote.zip");
        static readonly string ArquivoNick = Path.Combine(Arquivos, "ultimo-nick.txt");
        static readonly string ListaLight = Path.Combine(Arquivos, "light.txt");
        static readonly string EscolhaLight = Path.Combine(Arquivos, "usar-light.txt");

        static readonly HashSet<int> PidsJogo = new HashSet<int>();
        static Window janela;
        static DispatcherTimer monitor;
        static DateTime inicioLancamento = DateTime.MinValue;
        static bool ocupado, rodando, viuJogo, minimizou;
        static int semJogo, ramGb, ramMaxGb, ramSistemaGb;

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

            // Configuração direta de RAM do modpack
            ramSistemaGb = Memoria.TotalSistemaGb();
            ramMaxGb = Memoria.MaximoSeguroGb(ramSistemaGb);
            ramGb = Memoria.LerGb(CfgFreesm, ramMaxGb);
            Achar<StackPanel>("PainelRam").ToolTip = "Memória RAM usada pelo modpack (seu PC tem " + ramSistemaGb + " GB). Recomendado: 4 a 8 GB.";
            AtualizarRamUi();
            Achar<Button>("RamMenos").Click += (s, e) => AlterarRam(-1);
            Achar<Button>("RamMais").Click += (s, e) => AlterarRam(1);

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
            Achar<Button>("Jogar").Click += (s, e) =>
            {
                if (rodando) EncerrarJogo();
                else Jogar();
            };

            // Monitora continuamente se o jogo já está rodando (inclusive se o launcher for reaberto com o jogo aberto)
            monitor = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            monitor.Tick += (s, e) => AtualizarEstadoJogo();
            monitor.Start();
            if (JogoAberto(false) || FreesmEscondido)
            {
                rodando = true;
                viuJogo = JogoAberto(false);
                minimizou = true; // já estava aberto antes de abrir o launcher: não minimiza sozinho
                DefinirModoRodando(true, viuJogo ? "O jogo já está em execução. Use ENCERRAR para forçar o fechamento se travar."
                                                 : "O jogo está iniciando. Use ENCERRAR se precisar cancelar.");
            }
        }

        static void AlterarRam(int delta)
        {
            if (ocupado || rodando) return;
            var novo = Memoria.LimitarGb(ramGb + delta, ramMaxGb);
            if (novo == ramGb) return;
            ramGb = novo;
            Tentar(() => Memoria.SalvarGb(CfgFreesm, CfgInstancia, ramGb, ramMaxGb));
            AtualizarRamUi();
            Mostrar("Memória RAM do modpack ajustada para " + ramGb + " GB.", 0);
        }

        static void AtualizarRamUi()
        {
            Achar<TextBlock>("RamValor").Text = ramGb + " GB";
            bool livre = !ocupado && !rodando;
            Achar<Button>("RamMenos").IsEnabled = livre && ramGb > Memoria.MinimoGb;
            Achar<Button>("RamMais").IsEnabled = livre && ramGb < ramMaxGb;
        }

        static void DefinirControlesLivres(bool livre)
        {
            Achar<TextBox>("Nick").IsEnabled = livre;
            Achar<CheckBox>("Light").IsEnabled = livre;
            Achar<Button>("RamMenos").IsEnabled = livre && ramGb > Memoria.MinimoGb;
            Achar<Button>("RamMais").IsEnabled = livre && ramGb < ramMaxGb;
        }

        static void DefinirModoRodando(bool ativo, string mensagem)
        {
            rodando = ativo;
            var botao = Achar<Button>("Jogar");
            if (ativo)
            {
                botao.Style = (Style)Application.Current.Resources["Encerrar"];
                botao.Content = "ENCERRAR";
                botao.ToolTip = "Força o fechamento do Minecraft caso o jogo trave ou dê erro.";
                DefinirControlesLivres(false);
                Mostrar(mensagem, 1);
            }
            else
            {
                botao.Style = (Style)Application.Current.Resources["Jogar"];
                botao.Content = "JOGAR";
                botao.ToolTip = null;
                DefinirControlesLivres(!ocupado);
                Mostrar(mensagem, 0);
            }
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

        static List<int> AcharPidsJogo(bool apenasComJanela)
        {
            var nossosFreesm = new HashSet<int>();
            Aberto(Config.ProcessoFreesm, p => { nossosFreesm.Add(p.Id); return false; });

            var ativos = new HashSet<int>();
            var resultado = new List<int>();
            foreach (var p in Process.GetProcessesByName("javaw"))
                using (p)
                    try
                    {
                        bool ehNosso = PidsJogo.Contains(p.Id)
                            || nossosFreesm.Contains(Pai(p))
                            || p.MainModule.FileName.StartsWith(Freesm, StringComparison.OrdinalIgnoreCase);
                        if (!ehNosso) continue;
                        ativos.Add(p.Id);
                        PidsJogo.Add(p.Id);
                        if (!apenasComJanela || p.MainWindowHandle != IntPtr.Zero)
                            resultado.Add(p.Id);
                    }
                    catch (System.ComponentModel.Win32Exception) { }
                    catch (InvalidOperationException) { }

            PidsJogo.RemoveWhere(id => !ativos.Contains(id));
            return resultado;
        }

        static bool JogoAberto(bool comJanela) { return AcharPidsJogo(comJanela).Count > 0; }

        [System.Runtime.InteropServices.DllImport("ntdll.dll")]
        static extern int NtQueryInformationProcess(IntPtr processo, int classe, IntPtr[] info, int tamanho, IntPtr devolvido);
        static int Pai(Process p)
        {
            var info = new IntPtr[6];
            return NtQueryInformationProcess(p.Handle, 0, info, 6 * IntPtr.Size, IntPtr.Zero) == 0 ? (int)info[5].ToInt64() : 0;
        }

        static bool FreesmAberto { get { return Aberto(Config.ProcessoFreesm, p => true); } }
        static bool FreesmEscondido { get { return Aberto(Config.ProcessoFreesm, p => p.MainWindowHandle == IntPtr.Zero); } }

        static void AtualizarEstadoJogo()
        {
            if (ocupado) return;

            bool temJogo = JogoAberto(false);
            if (!rodando)
            {
                if (temJogo)
                {
                    viuJogo = true;
                    minimizou = true;
                    DefinirModoRodando(true, "O jogo está aberto. Clique em ENCERRAR se precisar forçar o fechamento.");
                }
                return;
            }

            if (temJogo)
            {
                viuJogo = true;
                semJogo = 0;
                if (!minimizou && JogoAberto(true))
                {
                    minimizou = true;
                    Mostrar("O jogo está aberto. Use ENCERRAR caso precise forçar o fechamento.", 1);
                    janela.WindowState = WindowState.Minimized;
                }
                return;
            }

            // Aguardando o Freesm baixar bibliotecas / abrir o Minecraft
            if (!viuJogo && (FreesmAberto || DateTime.UtcNow - inicioLancamento < TimeSpan.FromSeconds(5))) return;
            // O Freesm abre um Java rápido para validar versão antes do jogo em si
            if (viuJogo && !minimizou && FreesmAberto && ++semJogo < 10) return;

            viuJogo = false;
            minimizou = false;
            semJogo = 0;
            DefinirModoRodando(false, "Pronto para jogar Cobble Crashers.");
        }

        static void EncerrarJogo()
        {
            if (MessageBox.Show(janela, "Deseja forçar o fechamento do Minecraft agora?\n\nUse isso se o jogo travou ou deu erro.",
                    Config.Nome, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
                return;

            int fechados = 0;
            foreach (var pid in AcharPidsJogo(false))
                try { using (var p = Process.GetProcessById(pid)) { p.Kill(); fechados++; } }
                catch (Exception) { }

            foreach (var p in Process.GetProcessesByName(Config.ProcessoFreesm))
                using (p)
                    try
                    {
                        if (p.MainModule.FileName.StartsWith(Raiz, StringComparison.OrdinalIgnoreCase))
                        {
                            p.Kill();
                            fechados++;
                        }
                    }
                    catch (Exception) { }

            PidsJogo.Clear();
            viuJogo = false;
            minimizou = false;
            semJogo = 0;
            DefinirModoRodando(false, fechados > 0 ? "Jogo encerrado com sucesso. Pronto para jogar novamente." : "O jogo já havia sido fechado.");
        }

        static void Jogar()
        {
            if (JogoAberto(false) || FreesmEscondido)
            {
                viuJogo = JogoAberto(false);
                minimizou = true;
                DefinirModoRodando(true, "O jogo já está em execução. Clique em ENCERRAR para forçar o fechamento.");
                return;
            }

            string nick;
            try { nick = Contas.ValidarNick(Achar<TextBox>("Nick").Text); }
            catch (ErroConta e) { Mostrar(e.Message, 0); return; }

            try
            {
                Directory.CreateDirectory(Arquivos);
                File.WriteAllText(ArquivoNick, nick, new UTF8Encoding(false));
                Memoria.SalvarGb(CfgFreesm, CfgInstancia, ramGb, ramMaxGb);
            }
            catch (IOException) { }

            ocupado = true;
            Achar<Button>("Jogar").IsEnabled = false;
            DefinirControlesLivres(false);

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
                    if (erro != null) { DefinirControlesLivres(true); Mostrar(Explicar(erro), 0); return; }

                    // Não passar --offline: no Freesm, --offline bloqueia o download das bibliotecas do Minecraft/NeoForge.
                    // Com a conta do tipo "Offline" já garantida em accounts.json, --profile usa a conta offline E baixa as bibliotecas normalmente.
                    var args = "--launch \"" + Config.Instancia + "\"";
                    if (nick.Length > 0)
                        args += " --profile \"" + nick + "\"";
                    if (!Tentar(() => AbrirFreesm(args))) { DefinirControlesLivres(true); return; }

                    inicioLancamento = DateTime.UtcNow;
                    viuJogo = false;
                    minimizou = false;
                    semJogo = 0;
                    DefinirModoRodando(true, "Abrindo o Cobble Crashers (" + ramGb + " GB RAM)… Clique em ENCERRAR se precisar cancelar.");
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
            if (!File.Exists(CfgFreesm)) return;
            try
            {
                var linhas = File.ReadAllLines(CfgFreesm, Encoding.UTF8).ToList();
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
                if (mudou) File.WriteAllLines(CfgFreesm, linhas, new UTF8Encoding(false));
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
