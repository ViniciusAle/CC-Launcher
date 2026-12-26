using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Microsoft.Win32;

namespace CobbleCrashers
{
    public class ErroInstalacao : Exception { public ErroInstalacao(string m) : base(m) { } }

    /// <summary>Copia o launcher para o computador, atualiza por cima e desinstala.</summary>
    public static class Instalacao
    {
        public const string Exe = "Cobble Crashers.exe";
        const string Marca = ".cobblecrashers-launcher";
        const string Chave = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\CobbleCrashers";
        // Tudo o que o instalador cria na pasta. A desinstalação só apaga isto.
        static readonly string[] Nossos = { "arquivos", "prism", Exe, "LEIA-ME.txt", "erro.txt", Marca };
        // Ajustes do jogador: uma atualização não passa por cima.
        static readonly string[] DoJogador = { @"prism\prismlauncher.cfg", @"prism\instances\cobblecrashers\instance.cfg" };

        public static string PastaPadrao
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "CobbleCrashers"); }
        }

        static string Longo(string p) { return p.StartsWith(@"\\") ? p : @"\\?\" + Path.GetFullPath(p); }
        public static bool EhNossa(string pasta) { return File.Exists(Path.Combine(pasta, Marca)); }

        /// <summary>Se a pasta escolhida já tem outras coisas, usa uma subpasta só do launcher.</summary>
        public static string Destino(string escolhida)
        {
            var p = Path.GetFullPath(escolhida.Trim());
            if (EhNossa(p) || !Directory.Exists(p) || !Directory.EnumerateFileSystemEntries(p).Any()) return p;
            var sub = Path.Combine(p, "CobbleCrashers");
            if (EhNossa(sub) || !Directory.Exists(sub) || !Directory.EnumerateFileSystemEntries(sub).Any()) return sub;
            throw new ErroInstalacao("Essa pasta já tem outros arquivos. Escolha uma pasta vazia.");
        }

        public static void Copiar(Stream zip, string pasta, Action<double> avisar)
        {
            ExigirFechado(pasta);
            Directory.CreateDirectory(Longo(pasta));
            File.WriteAllText(Path.Combine(pasta, Marca), "Pasta criada pelo instalador do Cobble Crashers.");
            using (var z = new ZipArchive(zip, ZipArchiveMode.Read, true))
            {
                long total = Math.Max(1, z.Entries.Sum(e => e.Length)), feito = 0;
                foreach (var e in z.Entries)
                {
                    var rel = e.FullName.Replace('/', '\\');
                    if (rel.StartsWith(@"CobbleCrashers\")) rel = rel.Substring(@"CobbleCrashers\".Length);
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
            TirarEntradaAutomatica(Path.Combine(pasta, DoJogador[1]));
        }

        /// <summary>Até a versão 0.3.0 o jogo entrava sozinho no servidor, e esse ajuste ficou guardado em quem já instalou.</summary>
        static void TirarEntradaAutomatica(string cfg)
        {
            const string endereco = "JoinServerOnLaunchAddress=cobblecrashers.bed.net.br";
            if (!File.Exists(cfg)) return;
            var l = File.ReadAllLines(cfg).ToList();
            if (l.RemoveAll(x => x.Trim() == endereco) == 0) return;
            l.RemoveAll(x => x.StartsWith("JoinServerOnLaunch="));
            File.WriteAllLines(cfg, l);
        }

        static void ExigirFechado(string pasta)
        {
            var raiz = Path.GetFullPath(pasta).TrimEnd('\\') + "\\";
            foreach (var p in Process.GetProcesses())
                using (p)
                {
                    string exe;
                    try { if (p.Id == Process.GetCurrentProcess().Id) continue; exe = p.MainModule.FileName; }
                    catch (System.ComponentModel.Win32Exception) { continue; }  // processo do sistema
                    catch (InvalidOperationException) { continue; }             // já fechou
                    if (exe.StartsWith(raiz, StringComparison.OrdinalIgnoreCase))
                        throw new ErroInstalacao("Feche o Minecraft e o launcher do Cobble Crashers e tente de novo.");
                }
        }

        public static void CriarAtalho(string pastaDoAtalho, string pasta)
        {
            Directory.CreateDirectory(pastaDoAtalho);
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic a = shell.CreateShortcut(Path.Combine(pastaDoAtalho, "Cobble Crashers.lnk"));
            a.TargetPath = Path.Combine(pasta, Exe);
            a.WorkingDirectory = pasta;
            a.Description = "Jogar no Cobble Crashers";
            a.Save();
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
                k.SetValue("DisplayName", "Cobble Crashers");
                k.SetValue("DisplayVersion", versao);
                k.SetValue("Publisher", "Cobble Crashers");
                k.SetValue("DisplayIcon", exe);
                k.SetValue("InstallLocation", pasta);
                k.SetValue("UninstallString", "\"" + exe + "\" --desinstalar");
                k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1);
            }
        }

        /// <summary>Tira atalhos e registro, mas só se apontarem para esta pasta.</summary>
        public static void Desregistrar(string pasta)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(Chave))
                if (k == null || !string.Equals(Convert.ToString(k.GetValue("InstallLocation")), pasta, StringComparison.OrdinalIgnoreCase)) return;
            foreach (var d in new[] { Desktop, Iniciar }) File.Delete(Path.Combine(d, "Cobble Crashers.lnk"));
            Registry.CurrentUser.DeleteSubKeyTree(Chave, false);
        }

        public static void Apagar(string pasta)
        {
            if (!EhNossa(pasta)) throw new ErroInstalacao("Esta pasta não foi criada pelo instalador. Nada foi apagado.");
            ExigirFechado(pasta);
            foreach (var n in Nossos.Where(n => n != Marca))
            {
                var p = Path.Combine(Longo(pasta), n);
                if (Directory.Exists(p)) Directory.Delete(p, true); else File.Delete(p);
            }
            File.Delete(Path.Combine(pasta, Marca));
            if (!Directory.EnumerateFileSystemEntries(pasta).Any()) Directory.Delete(pasta);
        }

        /// <summary>O Prism precisa do Visual C++ da Microsoft; instala só se faltar ou for mais antigo. Devolve falso se não deu.</summary>
        public static bool GarantirVisualC(string pasta)
        {
            var setup = Path.Combine(pasta, @"prism\vc_redist\vc_redist.x64.exe");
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
            catch (System.ComponentModel.Win32Exception) { return false; } // a pessoa recusou a permissão
        }
    }
}
