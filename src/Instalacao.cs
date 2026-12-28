using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Microsoft.Win32;

namespace AstralLauncher
{
    public class ErroInstalacao : Exception { public ErroInstalacao(string m) : base(m) { } }

    /// <summary>Copia o launcher para o computador, atualiza preservando contas/opções e desinstala com segurança.</summary>
    public static class Instalacao
    {
        public const string Exe = Config.Exe;
        const string Marca = ".cobblecrashers-freesm";
        const string Chave = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + Config.PastaInstalacao;
        static readonly string[] Nossos = { "arquivos", Config.PastaFreesm, Exe, "LEIA-ME.txt", "erro.txt", Marca };
        static readonly string[] DoJogador =
        {
            Config.PastaFreesm + @"\" + Config.ConfigFreesm,
            Config.PastaFreesm + @"\accounts.json",
            Config.PastaFreesm + @"\instances\" + Config.Instancia + @"\instance.cfg",
            Config.PastaFreesm + @"\instances\" + Config.Instancia + @"\minecraft\options.txt",
            Config.PastaFreesm + @"\instances\" + Config.Instancia + @"\minecraft\servers.dat"
        };

        public static string PastaPadrao
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Config.PastaInstalacao); }
        }

        static string Longo(string p)
        {
            var full = Path.GetFullPath(p);
            return full.Length >= 240 && !full.StartsWith(@"\\") ? @"\\?\" + full : full;
        }
        public static bool EhNossa(string pasta) { return File.Exists(Path.Combine(pasta, Marca)); }

        public static string Destino(string escolhida)
        {
            var p = Path.GetFullPath(escolhida.Trim());
            if (EhNossa(p) || !Directory.Exists(p) || !Directory.EnumerateFileSystemEntries(p).Any()) return p;
            var sub = Path.Combine(p, Config.PastaInstalacao);
            if (EhNossa(sub) || !Directory.Exists(sub) || !Directory.EnumerateFileSystemEntries(sub).Any()) return sub;
            throw new ErroInstalacao("Essa pasta já tem outros arquivos. Escolha uma pasta vazia.");
        }

        public static void Copiar(Stream zip, string pasta, Action<double> avisar)
        {
            ExigirFechado(pasta);
            Directory.CreateDirectory(Longo(pasta));
            File.WriteAllText(Path.Combine(pasta, Marca), "Pasta criada pelo instalador do " + Config.Nome + ".");
            var prefixo = Config.PastaInstalacao + @"\";
            using (var z = new ZipArchive(zip, ZipArchiveMode.Read, true))
            {
                long total = Math.Max(1, z.Entries.Sum(e => e.Length)), feito = 0;
                foreach (var e in z.Entries)
                {
                    var rel = e.FullName.Replace('/', '\\');
                    if (rel.StartsWith(prefixo, StringComparison.OrdinalIgnoreCase)) rel = rel.Substring(prefixo.Length);
                    if (rel.Length == 0 || rel.EndsWith(@"\")) continue;
                    if (rel.Contains(":") || rel.StartsWith(@"\") || rel.Split('\\').Contains("..") || !Nossos.Contains(rel.Split('\\')[0]))
                        throw new ErroInstalacao("Arquivo inesperado no instalador: " + rel);
                    var destino = Path.Combine(Longo(pasta), rel);
                    if (!(DoJogador.Contains(rel, StringComparer.OrdinalIgnoreCase) && File.Exists(destino)))
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(destino));
                        e.ExtractToFile(destino, true);
                    }
                    feito += e.Length;
                    avisar((double)feito / total);
                }
            }
        }

        static void ExigirFechado(string pasta)
        {
            var raiz = Path.GetFullPath(pasta).TrimEnd('\\') + "\\";
            foreach (var p in Process.GetProcesses())
                using (p)
                {
                    string exe;
                    try { if (p.Id == Process.GetCurrentProcess().Id) continue; exe = p.MainModule.FileName; }
                    catch (System.ComponentModel.Win32Exception) { continue; }
                    catch (InvalidOperationException) { continue; }
                    if (exe.StartsWith(raiz, StringComparison.OrdinalIgnoreCase))
                        throw new ErroInstalacao("Feche o Minecraft e o " + Config.Nome + " e tente novamente.");
                }
        }

        public static void CriarAtalho(string pastaDoAtalho, string pasta)
        {
            Directory.CreateDirectory(pastaDoAtalho);
            var exe = Path.Combine(pasta, Exe);
            var url = "file:///" + exe.Replace('\\', '/');
            var conteudo = "[InternetShortcut]\r\nURL=" + url + "\r\nIconFile=" + exe + "\r\nIconIndex=0\r\n";
            File.WriteAllText(Path.Combine(pastaDoAtalho, Config.Nome + ".url"), conteudo, System.Text.Encoding.Default);
        }

        static string Desktop { get { return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); } }
        static string Iniciar { get { return Environment.GetFolderPath(Environment.SpecialFolder.Programs); } }

        public static void Registrar(string pasta, string versao, bool atalhoDesktop)
        {
            CriarAtalho(Iniciar, pasta);
            if (atalhoDesktop) CriarAtalho(Desktop, pasta);
            using (var k = Registry.CurrentUser.CreateSubKey(Chave))
            {
                var exe = Path.Combine(pasta, Exe);
                k.SetValue("DisplayName", Config.Nome);
                k.SetValue("DisplayVersion", versao);
                k.SetValue("Publisher", Config.Nome);
                k.SetValue("DisplayIcon", exe);
                k.SetValue("InstallLocation", pasta);
                k.SetValue("UninstallString", "\"" + exe + "\" --desinstalar");
                k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1);
            }
        }

        public static void Desregistrar(string pasta)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(Chave))
                if (k == null || !string.Equals(Convert.ToString(k.GetValue("InstallLocation")), pasta, StringComparison.OrdinalIgnoreCase)) return;
            foreach (var d in new[] { Desktop, Iniciar })
            {
                foreach (var ext in new[] { ".lnk", ".url" })
                {
                    var f = Path.Combine(d, Config.Nome + ext);
                    if (File.Exists(f)) File.Delete(f);
                }
            }
            Registry.CurrentUser.DeleteSubKeyTree(Chave, false);
        }

        public static void Apagar(string pasta)
        {
            if (!EhNossa(pasta)) throw new ErroInstalacao("Esta pasta não foi criada pelo instalador. Nada foi apagado.");
            ExigirFechado(pasta);
            foreach (var n in Nossos.Where(n => n != Marca))
            {
                var p = Path.Combine(Longo(pasta), n);
                if (Directory.Exists(p)) Directory.Delete(p, true);
                else if (File.Exists(p)) File.Delete(p);
            }
            File.Delete(Path.Combine(pasta, Marca));
            if (!Directory.EnumerateFileSystemEntries(pasta).Any()) Directory.Delete(pasta);
        }

        public static bool GarantirVisualC(string pasta)
        {
            var setup = Path.Combine(pasta, Config.PastaFreesm, @"vc_redist\vc_redist.x64.exe");
            if (!File.Exists(setup)) return true;
            var v = FileVersionInfo.GetVersionInfo(setup);
            using (var b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (var k = b.OpenSubKey(@"SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\X64"))
                if (k != null && Convert.ToInt32(k.GetValue("Installed", 0)) == 1 &&
                    new Version(Convert.ToInt32(k.GetValue("Major", 0)), Convert.ToInt32(k.GetValue("Minor", 0)), Convert.ToInt32(k.GetValue("Bld", 0)))
                        >= new Version(v.FileMajorPart, v.FileMinorPart, v.FileBuildPart)) return true;
            try
            {
                using (var p = Process.Start(new ProcessStartInfo(setup, "/install /passive /norestart") { UseShellExecute = true }))
                {
                    p.WaitForExit();
                    return new[] { 0, 1638, 1641, 3010 }.Contains(p.ExitCode);
                }
            }
            catch (System.ComponentModel.Win32Exception) { return false; }
        }
    }
}
