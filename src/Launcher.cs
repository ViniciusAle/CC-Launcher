using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

[assembly: AssemblyTitle(AstralLauncher.Config.Nome)]
[assembly: AssemblyDescription(AstralLauncher.Config.Descricao)]
[assembly: AssemblyCompany(AstralLauncher.Config.Empresa)]
[assembly: AssemblyProduct(AstralLauncher.Config.Nome)]
[assembly: AssemblyCopyright("Cobble Crashers")]
[assembly: AssemblyVersion(AstralLauncher.Config.Versao + ".0")]
[assembly: AssemblyFileVersion(AstralLauncher.Config.Versao + ".0")]
[assembly: AssemblyInformationalVersion(AstralLauncher.Config.Versao)]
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
        static readonly string ArquivoContas = Path.Combine(Freesm, "accounts.json");
        static readonly string ListaLight = Path.Combine(Arquivos, "light.txt");
        static readonly string EscolhaLight = Path.Combine(Arquivos, "usar-light.txt");

        static readonly HashSet<int> PidsJogo = new HashSet<int>();
        static Window janela;
        static DispatcherTimer monitor;
        static DateTime inicioLancamento = DateTime.MinValue;
        static DateTime ultimoWriteContas = DateTime.MinValue;
        static string nickOficial = "";
        static string urlUltimoVideo = Config.UrlYoutube;
        static string videoBannerAtual = "";
        static bool ocupado, rodando, viuJogo, minimizou, enviandoLog;
        static int semJogo, ramGb, ramMaxGb, ramSistemaGb;
        static volatile int pidContas;
        static int monitorandoContas;

        static T Achar<T>(string nome) where T : class { return (T)janela.FindName(nome); }

        [STAThread]
        static int Main(string[] args)
        {
            if (args.Contains("--preparar-java"))
            {
                try { new Java(Raiz).Garantir(Java.Candidatos(), (t, p) => { }); return 0; }
                catch (Exception) { return 0; }
            }
            if (args.Contains("--so-instalar"))
            {
                try { GarantirESincronizarPacote((t, p) => { }); return 0; }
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
                MessageBox.Show("Use Configurações do Windows > Aplicativos > Cobble Crashers para desinstalar.", Config.Nome);
                return;
            }
            if (MessageBox.Show("Desinstalar o " + Config.Nome + "?\n\nIsto também apaga as contas, opções, mundos e mods salvos nesta pasta.",
                    Config.Nome, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            var cmd = "/c ping 127.0.0.1 -n 3 > nul & rmdir /s /q \"" + pasta + "\"";
            Instalacao.Desregistrar(pasta);
            Process.Start(new ProcessStartInfo("cmd.exe", cmd) { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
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

            var campoNick = Achar<TextBox>("Nick");
            if (File.Exists(ArquivoNick))
                campoNick.Text = File.ReadAllText(ArquivoNick, Encoding.UTF8).Trim();
            AtualizarContaOficial(true);

            ramSistemaGb = Memoria.TotalSistemaGb();
            ramMaxGb = Memoria.MaximoSeguroGb(ramSistemaGb);
            ramGb = Memoria.LerGb(CfgFreesm, ramMaxGb);
            Achar<Border>("PainelRam").ToolTip = "Memória RAM usada pelo modpack (seu PC tem " + ramSistemaGb + " GB). Recomendado: 4 a 8 GB.";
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
                Mostrar(sim ? "Versão Leve ativada: o mod Punchy será desativado para deixar o jogo mais leve."
                            : "Versão completa ativada: todos os mods do Cobble Crashers serão carregados.", 0);
            });
            light.Checked += trocarLight;
            light.Unchecked += trocarLight;

            janela.Closing += (s, e) =>
            {
                if (ocupado && MessageBox.Show(janela, "O modpack ainda está sendo atualizado. Fechar mesmo assim?", Config.Nome, MessageBoxButton.YesNo) == MessageBoxResult.No)
                    e.Cancel = true;
            };
            janela.StateChanged += (s, e) => AtualizarPausaVideoBanner();

            var media = Achar<MediaElement>("BannerVideo");
            media.MediaEnded += (s, e) =>
            {
                media.Position = TimeSpan.Zero;
                if (!rodando && janela.WindowState != WindowState.Minimized) media.Play();
            };
            media.MediaFailed += (s, e) => PararVideoBanner();

            AtualizarBotaoVersao(null);
            Achar<Button>("Atualizar").Click += (s, e) => VerificarAtualizacaoManual();
            Achar<Button>("RedeDiscord").Click += (s, e) => Tentar(() => AbrirLink(Config.UrlDiscord));
            Achar<Button>("RedeInstagram").Click += (s, e) => Tentar(() => AbrirLink(Config.UrlInstagram));
            Achar<Button>("CardUltimoVideo").Click += (s, e) => Tentar(() => AbrirLink(urlUltimoVideo));
            Achar<Button>("Contas").Click += (s, e) => Tentar(() => AbrirContasFreesm());
            Achar<Button>("Pasta").Click += (s, e) => Tentar(() => { Directory.CreateDirectory(Jogo); Process.Start("explorer.exe", "\"" + Jogo + "\""); });
            Achar<Button>("Jogar").Click += (s, e) =>
            {
                if (rodando) EncerrarJogo();
                else Jogar();
            };
            Achar<Button>("CompartilharLog").Click += (s, e) => CompartilharLogJogo();

            AplicarVideoBanner(Midia.LerVideoCache(Arquivos));
            AplicarVideoYoutube(Midia.LerCacheYoutube(Arquivos));
            CarregarMidiaRemota();

            monitor = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            monitor.Tick += (s, e) => AtualizarEstadoJogo();
            monitor.Start();
            if (JogoAberto(false) || FreesmEscondido)
            {
                rodando = true;
                viuJogo = JogoAberto(false);
                minimizou = true;
                DefinirModoRodando(true, viuJogo ? "O jogo já está em execução. Use ENCERRAR para forçar o fechamento se travar."
                                                 : "O jogo está iniciando. Use ENCERRAR se precisar cancelar.");
            }
            else
            {
                ChecarAtualizacaoSilenciosa();
            }
        }

        static void AtualizarContaOficial(bool forcar)
        {
            DateTime writeAtual = File.Exists(ArquivoContas) ? File.GetLastWriteTimeUtc(ArquivoContas) : DateTime.MinValue;
            if (!forcar && writeAtual == ultimoWriteContas) return;
            ultimoWriteContas = writeAtual;

            var oficial = Contas.ObterOficial(ArquivoContas);
            var campoNick = Achar<TextBox>("Nick");
            var rotulo = Achar<TextBlock>("RotuloNick");
            var cadeado = Achar<TextBlock>("IconeCadeado");

            if (oficial != null)
            {
                nickOficial = oficial.Nick;
                campoNick.Text = oficial.Nick;
                campoNick.IsReadOnly = true;
                campoNick.IsHitTestVisible = false;
                campoNick.Focusable = false;
                campoNick.IsEnabled = true;
                cadeado.Visibility = Visibility.Visible;
                var tipo = string.Equals(oficial.Tipo, "MSA", StringComparison.OrdinalIgnoreCase) ? "MICROSOFT" : oficial.Tipo.ToUpperInvariant();
                rotulo.Text = "CONTA OFICIAL (" + tipo + ")";
                rotulo.Foreground = new SolidColorBrush(Color.FromRgb(0x54, 0xE1, 0xFF));
            }
            else
            {
                bool estavaOficial = nickOficial.Length > 0;
                nickOficial = "";
                campoNick.IsReadOnly = false;
                campoNick.IsHitTestVisible = true;
                campoNick.Focusable = true;
                campoNick.IsEnabled = !ocupado && !rodando;
                cadeado.Visibility = Visibility.Collapsed;
                rotulo.Text = "NICK NO JOGO";
                rotulo.Foreground = new SolidColorBrush(Color.FromRgb(0xB9, 0xAE, 0xD6));
                if (estavaOficial)
                    campoNick.Text = File.Exists(ArquivoNick) ? File.ReadAllText(ArquivoNick, Encoding.UTF8).Trim() : "";
            }
        }

        static void AtualizarBotaoVersao(string versaoNova)
        {
            var local = Atualizador.LerLocal(Path.Combine(Arquivos, "versao.json"));
            var versaoTxt = Achar<TextBlock>("VersaoTexto");
            var subTxt = Achar<TextBlock>("AtualizarSub");
            versaoTxt.Text = local != null && !string.IsNullOrEmpty(local.Versao)
                ? "Cobble Crashers v" + local.Versao
                : "Cobble Crashers • 1.21.1";

            if (!string.IsNullOrEmpty(versaoNova))
            {
                subTxt.Text = "⬇ Atualizar para v" + versaoNova;
                subTxt.Foreground = new SolidColorBrush(Color.FromRgb(0x54, 0xE1, 0xFF));
            }
            else
            {
                subTxt.Text = "↻ Verificar atualização";
                subTxt.Foreground = new SolidColorBrush(Color.FromRgb(0xB5, 0x9D, 0xFF));
            }
        }

        static void AplicarVideoYoutube(VideoYoutube video)
        {
            if (video == null) return;
            urlUltimoVideo = string.IsNullOrEmpty(video.Url) ? Config.UrlYoutube : video.Url;
            Achar<TextBlock>("TituloYoutube").Text = string.IsNullOrEmpty(video.Titulo) ? "Assistir no canal @CobbleCrashers" : video.Titulo;
            if (!string.IsNullOrEmpty(video.ThumbLocal) && File.Exists(video.ThumbLocal))
                try { Achar<Image>("ThumbYoutube").Source = Visual.CarregarImagem(video.ThumbLocal); } catch (Exception) { }
        }

        static void AplicarVideoBanner(string caminhoVideo)
        {
            var media = Achar<MediaElement>("BannerVideo");
            if (media == null) return;
            if (string.IsNullOrEmpty(caminhoVideo) || !File.Exists(caminhoVideo))
            {
                PararVideoBanner();
                return;
            }
            if (string.Equals(videoBannerAtual, caminhoVideo, StringComparison.OrdinalIgnoreCase) && media.Visibility == Visibility.Visible)
            {
                AtualizarPausaVideoBanner();
                return;
            }
            try
            {
                var anterior = videoBannerAtual;
                videoBannerAtual = caminhoVideo;
                media.Stop();
                media.Close();
                media.Source = new Uri(caminhoVideo, UriKind.Absolute);
                media.Visibility = Visibility.Visible;
                if (!rodando && janela.WindowState != WindowState.Minimized)
                    media.Play();
                else
                    media.Pause();

                // Limpa o slot antigo (A/B) se existir
                if (!string.IsNullOrEmpty(anterior) && !string.Equals(anterior, caminhoVideo, StringComparison.OrdinalIgnoreCase) && File.Exists(anterior))
                    try { File.Delete(anterior); } catch (IOException) { }
            }
            catch (Exception) { PararVideoBanner(); }
        }

        static void PararVideoBanner()
        {
            var media = Achar<MediaElement>("BannerVideo");
            videoBannerAtual = "";
            if (media == null) return;
            try
            {
                media.Stop();
                media.Close();
                media.Source = null;
            }
            catch (Exception) { }
            media.Visibility = Visibility.Collapsed;
        }

        static void AtualizarPausaVideoBanner()
        {
            var media = Achar<MediaElement>("BannerVideo");
            if (media == null || media.Visibility != Visibility.Visible || string.IsNullOrEmpty(videoBannerAtual)) return;
            try
            {
                if (rodando || janela.WindowState == WindowState.Minimized) media.Pause();
                else media.Play();
            }
            catch (Exception) { }
        }

        static void CarregarMidiaRemota()
        {
            var t = new Thread(() =>
            {
                try
                {
                    var res = Midia.AtualizarBannerMidia(Arquivos);
                    ImageSource img = null;
                    if (!string.IsNullOrEmpty(res.CaminhoImagem) && File.Exists(res.CaminhoImagem))
                        try { img = Visual.CarregarImagem(res.CaminhoImagem); } catch (Exception) { }

                    janela.Dispatcher.BeginInvoke((Action)(() =>
                    {
                        if (img != null)
                        {
                            var brush = Achar<ImageBrush>("Fundo");
                            if (brush != null) brush.ImageSource = img;
                        }
                        if (res.TemVideo) AplicarVideoBanner(res.CaminhoVideo);
                        else PararVideoBanner();
                    }));
                }
                catch (Exception) { }

                try
                {
                    var video = Midia.BuscarUltimoYoutube(Arquivos);
                    janela.Dispatcher.BeginInvoke((Action)(() =>
                    {
                        if (video != null) AplicarVideoYoutube(video);
                        else if (Achar<TextBlock>("TituloYoutube").Text.StartsWith("Carregando"))
                            Achar<TextBlock>("TituloYoutube").Text = "Ver vídeos no canal @CobbleCrashers";
                    }));
                }
                catch (Exception)
                {
                    janela.Dispatcher.BeginInvoke((Action)(() =>
                    {
                        if (Achar<TextBlock>("TituloYoutube").Text.StartsWith("Carregando"))
                            Achar<TextBlock>("TituloYoutube").Text = "Ver vídeos no canal @CobbleCrashers";
                    }));
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        static void ChecarAtualizacaoSilenciosa()
        {
            var t = new Thread(() =>
            {
                try
                {
                    var res = new Atualizador().Verificar(Arquivos);
                    if (res.TemAtualizacao)
                    {
                        janela.Dispatcher.BeginInvoke((Action)(() =>
                        {
                            if (ocupado || rodando) return;
                            AtualizarBotaoVersao(res.Remoto.Versao);
                            Mostrar(File.Exists(ArquivoPacoteMrpack)
                                ? "Nova versão do modpack disponível no GitHub (v" + res.Remoto.Versao + ")! Clique em Atualizar."
                                : "Pronto para baixar o modpack Cobble Crashers (v" + res.Remoto.Versao + "). Clique em JOGAR ou Atualizar.", 0);
                        }));
                    }
                    else
                    {
                        janela.Dispatcher.BeginInvoke((Action)(() => AtualizarBotaoVersao(null)));
                    }
                }
                catch (Exception) { }
            });
            t.IsBackground = true;
            t.Start();
        }

        static void VerificarAtualizacaoManual()
        {
            if (ocupado || rodando) return;
            ocupado = true;
            Achar<Button>("Jogar").IsEnabled = false;
            DefinirControlesLivres(false);
            Mostrar("Verificando atualizações do modpack no GitHub…", 0);
            CarregarMidiaRemota();

            var tarefa = new Thread(() =>
            {
                Exception erro = null;
                string mensagemFinal = null;
                int ultimo = -1; string texto = null;
                Action<string, double> reportar = (t, p) =>
                {
                    int agora = (int)(p * 200);
                    if (agora == ultimo && t == texto) return;
                    ultimo = agora; texto = t;
                    janela.Dispatcher.BeginInvoke((Action)(() => Mostrar(t + "…", p)));
                };

                try
                {
                    var atu = new Atualizador();
                    var res = atu.Verificar(Arquivos);
                    if (!res.TemAtualizacao)
                    {
                        mensagemFinal = "Você já está com a versão mais recente do modpack (v" + res.Remoto.Versao + ").";
                    }
                    else
                    {
                        atu.BaixarAtualizacao(res.Remoto, Arquivos, reportar);
                        SincronizarPacoteLocal(reportar);
                        mensagemFinal = "Modpack atualizado para v" + res.Remoto.Versao + "! Pronto para jogar.";
                    }
                }
                catch (Exception e) { erro = e; }

                janela.Dispatcher.BeginInvoke((Action)(() =>
                {
                    ocupado = false;
                    Achar<Button>("Jogar").IsEnabled = true;
                    DefinirControlesLivres(true);
                    if (erro != null) { Mostrar(Explicar(erro), 0); return; }
                    AtualizarBotaoVersao(null);
                    Mostrar(mensagemFinal, 0);
                }));
            });
            tarefa.IsBackground = true;
            tarefa.Start();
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
            if (nickOficial.Length == 0)
                Achar<TextBox>("Nick").IsEnabled = livre;
            Achar<CheckBox>("Light").IsEnabled = livre;
            Achar<Button>("Atualizar").IsEnabled = livre;
            Achar<Button>("RamMenos").IsEnabled = livre && ramGb > Memoria.MinimoGb;
            Achar<Button>("RamMais").IsEnabled = livre && ramGb < ramMaxGb;
        }

        static void DefinirModoRodando(bool ativo, string mensagem)
        {
            rodando = ativo;
            var botao = Achar<Button>("Jogar");
            var btnLog = Achar<Button>("CompartilharLog");
            if (ativo)
            {
                botao.Style = (Style)Application.Current.Resources["Encerrar"];
                botao.Content = "ENCERRAR";
                botao.ToolTip = "Força o fechamento do Minecraft caso o jogo trave ou dê erro.";
                btnLog.Visibility = Visibility.Visible;
                DefinirControlesLivres(false);
                Mostrar(mensagem, 1);
            }
            else
            {
                botao.Style = (Style)Application.Current.Resources["Jogar"];
                botao.Content = "JOGAR";
                botao.ToolTip = null;
                btnLog.Visibility = Visibility.Collapsed;
                DefinirControlesLivres(!ocupado);
                Mostrar(mensagem, 0);
            }
            AtualizarPausaVideoBanner();
        }

        static void CompartilharLogJogo()
        {
            if (enviandoLog) return;
            enviandoLog = true;
            var btn = Achar<Button>("CompartilharLog");
            var txt = Achar<TextBlock>("TextoCompartilharLog");
            btn.IsEnabled = false;
            txt.Text = "Enviando log…";
            Mostrar("Enviando log do jogo para o mclo.gs…", 1);

            var inicioRef = inicioLancamento;
            var t = new Thread(() =>
            {
                string url = null;
                Exception erro = null;
                try
                {
                    var conteudo = Logs.ColetarLog(Jogo, Freesm, inicioRef);
                    url = Logs.EnviarMclogs(conteudo);
                }
                catch (Exception e) { erro = e; }

                janela.Dispatcher.BeginInvoke((Action)(() =>
                {
                    enviandoLog = false;
                    btn.IsEnabled = true;
                    if (erro != null)
                    {
                        txt.Text = "Compartilhar log";
                        Mostrar(Explicar(erro), rodando ? 1 : 0);
                        return;
                    }

                    try { Clipboard.SetText(url); } catch (Exception) { }
                    try { AbrirLink(url); } catch (Exception) { }
                    txt.Text = "✓ Link copiado!";
                    Mostrar("Log enviada! Link copiado e aberto no navegador: " + url, rodando ? 1 : 0);

                    var timerVolta = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.5) };
                    timerVolta.Tick += (s2, e2) =>
                    {
                        timerVolta.Stop();
                        if (!enviandoLog) txt.Text = "Compartilhar log";
                    };
                    timerVolta.Start();
                }));
            });
            t.IsBackground = true;
            t.Start();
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

        // Usa a API pública CreateToolhelp32Snapshot (kernel32.dll) para mapear processos filhos sem chamar ntdll.dll
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct PROCESSENTRY32
        {
            public uint dwSize;
            public uint cntUsage;
            public uint th32ProcessID;
            public IntPtr th32DefaultHeapID;
            public uint th32ModuleID;
            public uint cntThreads;
            public uint th32ParentProcessID;
            public int pcPriClassBase;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szExeFile;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool Process32First(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool Process32Next(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool CloseHandle(IntPtr hObject);

        static Dictionary<int, int> MapaPais()
        {
            var mapa = new Dictionary<int, int>();
            var snap = CreateToolhelp32Snapshot(2, 0); // TH32CS_SNAPPROCESS
            if (snap == IntPtr.Zero || snap == new IntPtr(-1)) return mapa;
            try
            {
                var e = new PROCESSENTRY32 { dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32)) };
                if (Process32First(snap, ref e))
                {
                    do { mapa[(int)e.th32ProcessID] = (int)e.th32ParentProcessID; }
                    while (Process32Next(snap, ref e));
                }
            }
            finally { CloseHandle(snap); }
            return mapa;
        }

        static List<int> AcharPidsJogo(bool apenasComJanela)
        {
            var nossosFreesm = new HashSet<int>();
            Aberto(Config.ProcessoFreesm, p => { nossosFreesm.Add(p.Id); return false; });
            var pais = nossosFreesm.Count > 0 ? MapaPais() : null;

            var ativos = new HashSet<int>();
            var resultado = new List<int>();
            foreach (var p in Process.GetProcessesByName("javaw"))
                using (p)
                    try
                    {
                        int pai = 0;
                        bool filhoFreesm = pais != null && pais.TryGetValue(p.Id, out pai) && nossosFreesm.Contains(pai);
                        bool ehNosso = PidsJogo.Contains(p.Id)
                            || filhoFreesm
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
        static bool FreesmAberto { get { return Aberto(Config.ProcessoFreesm, p => p.Id != pidContas); } }
        static bool FreesmEscondido { get { return Aberto(Config.ProcessoFreesm, p => p.Id != pidContas && p.MainWindowHandle == IntPtr.Zero); } }

        static void AtualizarEstadoJogo()
        {
            RenomearJanelasFreesm();
            AtualizarContaOficial(false);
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

            if (!viuJogo && (FreesmAberto || DateTime.UtcNow - inicioLancamento < TimeSpan.FromSeconds(5))) return;
            if (viuJogo && !minimizou && FreesmAberto && ++semJogo < 25) return;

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

            AtualizarContaOficial(true);
            bool usandoOficial = nickOficial.Length > 0;
            string nick;
            if (usandoOficial)
            {
                nick = nickOficial;
            }
            else
            {
                try { nick = Contas.ValidarNick(Achar<TextBox>("Nick").Text); }
                catch (ErroConta e) { Mostrar(e.Message, 0); return; }
            }

            try
            {
                Directory.CreateDirectory(Arquivos);
                if (!usandoOficial)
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
                Action<string, double> reportar = (t, p) =>
                {
                    int agora = (int)(p * 200);
                    if (agora == ultimo && t == texto) return;
                    ultimo = agora; texto = t;
                    janela.Dispatcher.BeginInvoke((Action)(() => Mostrar(t + "…", p)));
                };
                try
                {
                    try { new Java(Raiz).Garantir(Java.Candidatos(), reportar); } catch (Exception) { }
                    GarantirESincronizarPacote(reportar);
                    if (!usandoOficial && nick.Length > 0)
                        Contas.GarantirOffline(ArquivoContas, nick);
                }
                catch (Exception e) { erro = e; }

                janela.Dispatcher.BeginInvoke((Action)(() =>
                {
                    ocupado = false;
                    Achar<Button>("Jogar").IsEnabled = true;
                    if (erro != null) { DefinirControlesLivres(true); Mostrar(Explicar(erro), 0); return; }

                    AtualizarBotaoVersao(null);
                    var args = "--launch \"" + Config.Instancia + "\"";
                    if (nick.Length > 0)
                        args += " --profile \"" + nick + "\"";
                    pidContas = 0;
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

        static void AbrirLink(string url)
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }

        static string Explicar(Exception e)
        {
            if (e is ErroPacote || e is ErroConta || e is ErroAtualizacao || e is ErroLog) return e.Message;
            if (e is WebException) return "Não foi possível conectar ao servidor de arquivos. Verifique sua internet e tente novamente.";
            if (e is UnauthorizedAccessException || e is IOException) return "Não foi possível gravar os arquivos. Feche o Minecraft e tente novamente. (" + e.Message + ")";
            return "Algo deu errado: " + e.Message;
        }

        static void GarantirESincronizarPacote(Action<string, double> avisar)
        {
            if (!File.Exists(ArquivoPacoteMrpack) && !File.Exists(ArquivoPacoteZip))
            {
                var atu = new Atualizador();
                var remoto = atu.ConsultarRemoto();
                atu.BaixarAtualizacao(remoto, Arquivos, avisar);
            }
            SincronizarPacoteLocal(avisar);
        }

        static void SincronizarPacoteLocal(Action<string, double> avisar)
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
            foreach (var antigo in new[] { "Prism Launcher", "PolyMC", "MultiMC", "PineconeMC" })
            {
                var marca = Path.Combine(Freesm, antigo + "_nomigrate.txt");
                if (!File.Exists(marca)) try { File.WriteAllText(marca, ""); } catch (IOException) { }
            }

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

        delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
        [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr hWnd, ref POINT lpPoint);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextLengthW(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetWindowTextW(IntPtr hWnd, string lpString);

        const int GWL_EXSTYLE = -20;
        const int WS_EX_LAYERED = 0x80000;
        const uint LWA_ALPHA = 0x2;
        const int SW_HIDE = 0;
        const int SW_SHOW = 5;
        const uint WM_CLOSE = 0x0010;
        const uint WM_SETICON = 0x0080;

        static System.Drawing.Icon iconeApp;
        static IntPtr IconeAppHandle()
        {
            if (iconeApp == null)
            {
                try { iconeApp = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); }
                catch (Exception) { }
            }
            return iconeApp != null ? iconeApp.Handle : IntPtr.Zero;
        }

        static void RenomearJanelasFreesm()
        {
            var pids = new HashSet<uint>();
            foreach (var p in Process.GetProcessesByName(Config.ProcessoFreesm))
                using (p)
                    try { if (p.MainModule.FileName.StartsWith(Raiz, StringComparison.OrdinalIgnoreCase)) pids.Add((uint)p.Id); }
                    catch (System.ComponentModel.Win32Exception) { }
                    catch (InvalidOperationException) { }
            if (pids.Count == 0) return;

            var hIcon = IconeAppHandle();
            EnumWindows((hWnd, lParam) =>
            {
                uint pid;
                GetWindowThreadProcessId(hWnd, out pid);
                if (!pids.Contains(pid)) return true;
                int len = GetWindowTextLengthW(hWnd);
                if (len <= 0 || len > 512) return true;
                var sb = new StringBuilder(len + 1);
                GetWindowTextW(hWnd, sb, sb.Capacity);
                var atual = sb.ToString();
                var novo = Config.NormalizarTituloJanela(atual);
                if (!string.Equals(atual, novo, StringComparison.Ordinal))
                    SetWindowTextW(hWnd, novo);
                if (hIcon != IntPtr.Zero && IsWindowVisible(hWnd))
                {
                    SendMessage(hWnd, WM_SETICON, IntPtr.Zero, hIcon);
                    SendMessage(hWnd, WM_SETICON, (IntPtr)1, hIcon);
                }
                return true;
            }, IntPtr.Zero);
        }

        static void ClicarElemento(IntPtr hwnd, Rect r)
        {
            if (hwnd == IntPtr.Zero || r.IsEmpty || r.Width <= 0 || r.Height <= 0) return;
            var pt = new POINT { X = (int)(r.Left + r.Width / 2), Y = (int)(r.Top + r.Height / 2) };
            ScreenToClient(hwnd, ref pt);
            var lParam = (IntPtr)((pt.Y << 16) | (pt.X & 0xFFFF));
            PostMessage(hwnd, 0x0201, (IntPtr)1, lParam);
            Thread.Sleep(25);
            PostMessage(hwnd, 0x0202, IntPtr.Zero, lParam);
        }

        static AutomationElement AcharPorNome(AutomationElement raiz, params string[] nomes)
        {
            foreach (var nome in nomes)
            {
                var el = raiz.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.NameProperty, nome));
                if (el != null) return el;
            }
            return null;
        }

        static int AcharPidFreesmNosso()
        {
            foreach (var p in Process.GetProcessesByName(Config.ProcessoFreesm))
                using (p)
                    try { if (p.MainModule.FileName.StartsWith(Raiz, StringComparison.OrdinalIgnoreCase)) return p.Id; }
                    catch (System.ComponentModel.Win32Exception) { }
                    catch (InvalidOperationException) { }
            return 0;
        }

        static void OcultarJanelaPrincipal(IntPtr hwnd, bool invisivel)
        {
            if (hwnd == IntPtr.Zero) return;
            int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
            if ((ex & WS_EX_LAYERED) == 0) SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_LAYERED);
            SetLayeredWindowAttributes(hwnd, 0, invisivel ? (byte)0 : (byte)255, LWA_ALPHA);
        }

        /// <summary>Abre somente a janela Configurações > Contas do CobbleCrashers, mantendo a janela principal oculta.</summary>
        static void AbrirContasFreesm()
        {
            int pidExistente = AcharPidFreesmNosso();
            int pidAlvo = pidExistente;
            bool criouProcesso = false;
            if (pidAlvo == 0)
            {
                var proc = AbrirFreesm("");
                if (proc != null)
                {
                    pidAlvo = proc.Id;
                    pidContas = pidAlvo;
                    criouProcesso = true;
                }
            }
            else if (rodando || JogoAberto(false))
            {
                // Se o jogo já está rodando em modo headless, pede à instância única para abrir a UI
                AbrirFreesm("");
            }
            if (pidAlvo == 0) return;

            var t = new Thread(() =>
            {
                try { NavegarParaContas(pidAlvo, criouProcesso); }
                catch (Exception) { }
            });
            t.IsBackground = true;
            t.Start();
        }

        static void NavegarParaContas(int pid, bool criouProcesso)
        {
            var sw = Stopwatch.StartNew();
            AutomationElement mainWin = null;
            AutomationElement dlg = null;

            while (sw.Elapsed.TotalSeconds < 12 && mainWin == null && dlg == null)
            {
                var wins = AutomationElement.RootElement.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, pid));
                foreach (AutomationElement w in wins)
                {
                    string aid;
                    try { aid = w.Current.AutomationId; }
                    catch (ElementNotAvailableException) { continue; }
                    if (aid == "Application.PageDialog") { dlg = w; break; }
                    if (aid == "Application.MainWindow") { mainWin = w; break; }
                    if (aid == "Application.SetupWizard")
                    {
                        var fin = w.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, "Application.SetupWizard.QWidget.qt_wizard_finish"));
                        if (fin != null)
                        {
                            ClicarElemento(new IntPtr(w.Current.NativeWindowHandle), fin.Current.BoundingRectangle);
                            Thread.Sleep(400);
                        }
                    }
                }
                if (mainWin == null && dlg == null) Thread.Sleep(60);
            }

            IntPtr mainHwnd = mainWin != null ? new IntPtr(mainWin.Current.NativeWindowHandle) : IntPtr.Zero;
            bool ocultarMain = mainHwnd != IntPtr.Zero;

            if (dlg == null && mainWin != null)
            {
                var filhas = mainWin.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.AutomationIdProperty, "Application.PageDialog"));
                if (filhas.Count > 0) dlg = filhas[0];
            }

            if (dlg == null && mainWin != null)
            {
                if (ocultarMain) OcultarJanelaPrincipal(mainHwnd, true);
                var cfg = AcharPorNome(mainWin, "Configurações", "Settings");
                if (cfg != null)
                {
                    ClicarElemento(mainHwnd, cfg.Current.BoundingRectangle);
                    for (int i = 0; i < 45 && dlg == null; i++)
                    {
                        Thread.Sleep(80);
                        var all = AutomationElement.RootElement.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, pid));
                        foreach (AutomationElement w in all)
                            try { if (w.Current.AutomationId == "Application.PageDialog") { dlg = w; break; } }
                            catch (ElementNotAvailableException) { }
                        if (dlg == null)
                        {
                            var filhas = mainWin.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.AutomationIdProperty, "Application.PageDialog"));
                            if (filhas.Count > 0) dlg = filhas[0];
                        }
                    }
                }
            }

            if (dlg == null)
            {
                if (ocultarMain)
                {
                    OcultarJanelaPrincipal(mainHwnd, false);
                    ShowWindow(mainHwnd, SW_SHOW);
                    SetForegroundWindow(mainHwnd);
                }
                if (pidContas == pid) pidContas = 0;
                return;
            }

            if (ocultarMain) ShowWindow(mainHwnd, SW_HIDE);
            IntPtr dlgHwnd = new IntPtr(dlg.Current.NativeWindowHandle);
            RenomearJanelasFreesm();

            // Clica de fato no item "Contas" para o Qt trocar o painel direito para a aba de Contas
            for (int tentativa = 0; tentativa < 4; tentativa++)
            {
                if (AcharPorNome(dlg, "Adicionar conta Microsoft", "Add Microsoft") != null) break;
                var contas = AcharPorNome(dlg, "Contas", "Accounts");
                if (contas != null) ClicarElemento(dlgHwnd, contas.Current.BoundingRectangle);
                Thread.Sleep(200);
            }

            SetForegroundWindow(dlgHwnd);
            RenomearJanelasFreesm();

            // Aguarda o fechamento da janela de Contas e encerra a janela principal oculta de forma limpa
            if (!ocultarMain || Interlocked.CompareExchange(ref monitorandoContas, 1, 0) != 0) return;
            try
            {
                while (IsWindow(dlgHwnd) && IsWindowVisible(dlgHwnd))
                    Thread.Sleep(200);

                if (criouProcesso && !rodando && !JogoAberto(false) && IsWindow(mainHwnd))
                    PostMessage(mainHwnd, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            }
            finally
            {
                if (pidContas == pid) pidContas = 0;
                Interlocked.Exchange(ref monitorandoContas, 0);
            }
        }

        static Process AbrirFreesm(string args)
        {
            var exe = Path.Combine(Freesm, Config.ExeFreesm);
            if (!File.Exists(exe))
                throw new ErroPacote("Falta o executável \"" + Config.ExeFreesm + "\" na pasta \"" + Config.PastaFreesm + "\".");
            GarantirAjustesFreesm();
            var i = new ProcessStartInfo(exe, args) { WorkingDirectory = Freesm, UseShellExecute = false };
            i.EnvironmentVariables.Remove(Config.EnvDataDirFreesm);
            return Process.Start(i);
        }
    }
}
