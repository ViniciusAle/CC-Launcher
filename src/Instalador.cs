using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

[assembly: AssemblyTitle("Instalador do Cobble Crashers")]
[assembly: AssemblyProduct("Cobble Crashers Launcher")]
[assembly: AssemblyVersion("0.4.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.7.2")]

namespace CobbleCrashers
{
    static class Instalador
    {
        static Window janela;
        static string pasta;
        static bool ocupado, pronto;
        static T Achar<T>(string nome) where T : class { return (T)janela.FindName(nome); }
        static Stream Conteudo() { return Assembly.GetExecutingAssembly().GetManifestResourceStream("launcher.zip"); }

        [STAThread]
        static int Main(string[] args)
        {
            // Teste sem janela: --silencioso PASTA (sem atalhos, registro nem Visual C++; o Java entra).
            if (args.Length == 2 && args[0] == "--silencioso")
            {
                try
                {
                    var destino = Instalacao.Destino(args[1]);
                    using (var z = Conteudo()) Instalacao.Copiar(z, destino, p => { });
                    Console.WriteLine("Java: " + new Java(destino).Garantir(Java.Candidatos(), (t, p) => { }));
                    return 0;
                }
                catch (Exception e) { Console.Error.WriteLine(e.Message); return 1; }
            }
            var arte = Path.Combine(Path.GetTempPath(), "CobbleCrashers-arte-" + Guid.NewGuid().ToString("N"));
            try
            {
                SoltarArte(arte);
                var app = new Application();
                Abrir(arte, args.Length == 2 && args[0] == "--pasta" ? args[1] : Instalacao.PastaPadrao);
                app.Run(janela);
            }
            finally
            {
                // As fontes podem continuar presas até o programa fechar; sobra pouca coisa na pasta temporária.
                try { Directory.Delete(arte, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            return 0;
        }

        static void SoltarArte(string arte)
        {
            Directory.CreateDirectory(Path.Combine(arte, "fontes"));
            using (var s = Conteudo())
            using (var z = new ZipArchive(s))
                foreach (var e in z.Entries)
                {
                    var n = e.FullName.Replace('/', '\\');
                    if (n.EndsWith(@"arquivos\fundo.jpg") || n.EndsWith(@"arquivos\logo-64.png")) e.ExtractToFile(Path.Combine(arte, e.Name.Split('\\').Last()));
                    else if (n.Contains(@"arquivos\fontes\") && n.EndsWith(".ttf")) e.ExtractToFile(Path.Combine(arte, "fontes", n.Split('\\').Last()));
                }
        }

        static void Abrir(string arte, string inicial)
        {
            janela = Visual.Abrir("Instalador.xaml", arte);
            Escolher(inicial);
            janela.Closing += (s, e) => { if (ocupado) e.Cancel = true; };
            Achar<Button>("Mudar").Click += (s, e) =>
            {
                using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "Onde instalar o Cobble Crashers?", SelectedPath = pasta })
                    if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) Escolher(d.SelectedPath);
            };
            Achar<Button>("Acao").Click += (s, e) => { if (pronto) Jogar(); else Instalar(); };
        }

        static void Escolher(string p)
        {
            try
            {
                pasta = Instalacao.Destino(p);
                Achar<TextBlock>("Pasta").Text = pasta;
                Achar<TextBlock>("Pasta").ToolTip = pasta;
                bool atualiza = Instalacao.EhNossa(pasta);
                Achar<Button>("Acao").Content = atualiza ? "Atualizar" : "Instalar";
                Mostrar(atualiza ? "Já está instalado aqui. O login e as opções serão mantidos." : "Pronto para instalar.", 0);
            }
            catch (Exception e) { Mostrar(Explicar(e), 0); }
        }

        static void Instalar()
        {
            bool atalho = Achar<CheckBox>("Atalho").IsChecked == true;
            Ocupar(true);
            var t = new Thread(() =>
            {
                Exception erro = null; bool vc = true, java = true; int ultimo = -1;
                try
                {
                    using (var z = Conteudo())
                        Instalacao.Copiar(z, pasta, p =>
                        {
                            int agora = (int)(p * 100);
                            if (agora == ultimo) return;
                            ultimo = agora;
                            NaJanela(() => Mostrar("Copiando os arquivos… " + agora + "%", p));
                        });
                    NaJanela(() => Mostrar("Conferindo o Visual C++ da Microsoft. O Windows pode pedir permissão.", 1));
                    vc = Instalacao.GarantirVisualC(pasta);
                    // Sem internet a instalação continua: o Prism baixa o Java no primeiro Jogar.
                    try
                    {
                        string antes = null;
                        new Java(pasta).Garantir(Java.Candidatos(), (texto, p) =>
                        {
                            if (texto == antes) return;
                            antes = texto;
                            NaJanela(() => Mostrar(texto, p));
                        });
                    }
                    catch (Exception) { java = false; }
                    Instalacao.Registrar(pasta, Assembly.GetExecutingAssembly().GetName().Version.ToString(3), atalho);
                }
                catch (Exception e) { erro = e; }
                NaJanela(() =>
                {
                    Ocupar(false);
                    if (erro != null) { Mostrar(Explicar(erro), 0); return; }
                    pronto = true;
                    Achar<StackPanel>("Opcoes").Visibility = Visibility.Collapsed;
                    Achar<Button>("Acao").Content = "Abrir";
                    Mostrar(vc ? java ? "Tudo pronto! Para jogar, entre com a conta Microsoft que tem o Minecraft."
                                    : "Instalado, mas o Java não baixou agora. Ele será baixado quando você clicar em Jogar."
                               : "Instalado, mas faltou o Visual C++ da Microsoft. Se o login não abrir, rode o instalador de novo e aceite a permissão.", 1);
                });
            });
            t.SetApartmentState(ApartmentState.STA); // exigido para criar os atalhos
            t.IsBackground = true;
            t.Start();
        }

        static void Jogar()
        {
            try
            {
                Process.Start(new ProcessStartInfo(Path.Combine(pasta, Instalacao.Exe)) { WorkingDirectory = pasta, UseShellExecute = false });
                janela.Close();
            }
            catch (Exception e) { Mostrar(Explicar(e), 1); }
        }

        static void Ocupar(bool sim)
        {
            ocupado = sim;
            foreach (var b in new[] { "Acao", "Mudar", "Fechar" }) Achar<Button>(b).IsEnabled = !sim;
            Achar<CheckBox>("Atalho").IsEnabled = !sim;
        }

        static void NaJanela(Action a) { janela.Dispatcher.BeginInvoke(a); }

        static void Mostrar(string texto, double p)
        {
            Achar<TextBlock>("Estado").Text = texto;
            Achar<Border>("Barra").Width = Achar<Grid>("Trilho").ActualWidth * p;
        }

        static string Explicar(Exception e)
        {
            if (e is ErroInstalacao) return e.Message;
            if (e is UnauthorizedAccessException) return "O Windows não deixou gravar nessa pasta. Escolha outra, como Documentos.";
            if (e is IOException) return "Não deu para copiar. Feche o jogo e confira o espaço no disco. (" + e.Message + ")";
            return "Algo deu errado: " + e.Message;
        }
    }
}
