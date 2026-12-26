using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace CobbleCrashers
{
    public class ErroJava : Exception { public ErroJava(string m) : base(m) { } }

    /// <summary>
    /// Deixa o Java pronto já na instalação, com as regras do Prism 12: procura nos mesmos lugares, testa com o
    /// JavaCheck.jar dele e, se faltar, baixa o mesmo Java da Mojang para a mesma pasta. Se algo falhar aqui,
    /// o próprio Prism ainda baixa o Java no primeiro Jogar.
    /// </summary>
    public class Java
    {
        // O que o Minecraft 1.21.1 pede (compatibleJavaMajors e compatibleJavaName em meta.prismlauncher.org).
        public const int Major = 21;
        const string Nome = "java-runtime-delta", Sistema = "windows-x64";
        const string Lista = "https://meta.prismlauncher.org/v1/net.minecraft.java/";
        static readonly string[] Sites = { "meta.prismlauncher.org", "piston-meta.mojang.com", "piston-data.mojang.com" };

        readonly string prism, instancia;
        readonly Func<string, byte[]> baixar;
        readonly Func<string, bool> serve;

        public Java(string pasta) : this(pasta, Baixar, null) { }
        public Java(string pasta, Func<string, byte[]> baixar, Func<string, bool> serve)
        {
            prism = Path.Combine(pasta, "prism");
            instancia = Path.Combine(prism, @"instances\cobblecrashers\instance.cfg");
            this.baixar = baixar;
            this.serve = serve ?? Testar;
        }

        string Proprio { get { return Path.Combine(prism, "java", Nome); } }

        /// <summary>Devolve o caminho do javaw.exe que o jogo vai usar.</summary>
        public string Garantir(IEnumerable<string> candidatos, Action<string, double> avisar)
        {
            avisar("Procurando o Java " + Major + "…", 0);
            var escolhido = LerEscolhido(File.ReadAllText(instancia));
            if (escolhido != null && File.Exists(escolhido)) return escolhido; // mesma regra do Prism
            var javaw = Path.Combine(Proprio, @"bin\javaw.exe");
            if (File.Exists(javaw)) return javaw; // o Prism acha sozinho
            foreach (var c in candidatos.Distinct(StringComparer.OrdinalIgnoreCase))
                if (VersaoCerta(c) && serve(c))
                {
                    File.WriteAllText(instancia, Escolher(File.ReadAllText(instancia), c), new UTF8Encoding(false));
                    return c;
                }
            BaixarJava(avisar);
            return javaw;
        }

        // ---- Procurar ----

        /// <summary>Os lugares em que o Prism procura um Java de 64 bits no Windows, na mesma ordem.</summary>
        public static List<string> Candidatos()
        {
            var r = new List<string>();
            const string msi = @"\hotspot\MSI", j9 = @"\openj9\MSI";
            DoRegistro(r, @"JavaSoft\Java Runtime Environment", "JavaHome", "");
            DoRegistro(r, @"JavaSoft\JRE", "JavaHome", "");
            DoRegistro(r, @"AdoptOpenJDK\JRE", "Path", msi);
            DoRegistro(r, @"Eclipse Adoptium\JRE", "Path", msi);
            DoRegistro(r, @"Semeru\JRE", "Path", j9);
            DoRegistro(r, @"JavaSoft\Java Development Kit", "JavaHome", "");
            DoRegistro(r, @"JavaSoft\JDK", "JavaHome", "");
            DoRegistro(r, @"AdoptOpenJDK\JDK", "Path", msi);
            DoRegistro(r, @"Eclipse Foundation\JDK", "Path", msi);
            DoRegistro(r, @"Eclipse Adoptium\JDK", "Path", msi);
            DoRegistro(r, @"Semeru\JDK", "Path", j9);
            DoRegistro(r, @"Microsoft\JDK", "Path", msi);
            DoRegistro(r, @"Azul Systems\Zulu", "InstallationPath", "");
            DoRegistro(r, @"BellSoft\Liberica", "InstallationPath", "");

            // Java do launcher oficial do Minecraft: runtime\<nome>\<sistema>\<nome>\bin
            foreach (var raiz in new[] {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @".minecraft\runtime"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Packages\Microsoft.4297127D64EC6_8wekyb3d8bbwe\LocalCache\Local\runtime"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Minecraft Launcher\runtime") })
                r.Add(Path.Combine(raiz, Nome, Sistema, Nome, @"bin\javaw.exe"));

            var listas = (Environment.GetEnvironmentVariable("PRISMLAUNCHER_JAVA_PATHS") ?? "").Split(';')
                .Concat((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';').Select(p => p.Trim().Trim('"').TrimEnd('\\', '/') + @"\javaw.exe"));
            foreach (var p in listas)
                try { if (Path.IsPathRooted(p) && Path.GetPathRoot(p).Length > 1) r.Add(Path.GetFullPath(p)); }
                catch (ArgumentException) { } catch (NotSupportedException) { } catch (PathTooLongException) { } // entrada estragada no PATH
            return r;
        }

        static void DoRegistro(List<string> r, string chave, string valor, string sufixo)
        {
            foreach (var h in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
                using (var b = RegistryKey.OpenBaseKey(h, RegistryView.Registry64))
                using (var k = b.OpenSubKey(@"SOFTWARE\" + chave))
                    if (k != null)
                        foreach (var sub in k.GetSubKeyNames())
                            try
                            {
                                using (var v = k.OpenSubKey(sub + sufixo))
                                {
                                    var casa = v == null ? null : v.GetValue(valor) as string;
                                    if (!string.IsNullOrWhiteSpace(casa)) r.Add(Path.Combine(casa.Trim(), @"bin\javaw.exe"));
                                }
                            }
                            catch (System.Security.SecurityException) { }
                            catch (ArgumentException) { }
        }

        /// <summary>Lê a versão no arquivo "release", sem executar nada. Os atalhos da Oracle no PATH não têm esse arquivo e ficam de fora.</summary>
        public static bool VersaoCerta(string javaw)
        {
            try
            {
                var release = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(javaw)), "release");
                if (!File.Exists(javaw) || !File.Exists(release)) return false;
                var linha = File.ReadLines(release).FirstOrDefault(l => l.StartsWith("JAVA_VERSION="));
                return linha != null && linha.Substring(13).Trim('"', ' ').Split('.', '-', '+')[0] == Major.ToString();
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (ArgumentException) { return false; }
        }

        /// <summary>Roda o mesmo teste do Prism: precisa abrir, ser da versão certa e de 64 bits.</summary>
        bool Testar(string javaw)
        {
            var java = Path.Combine(Path.GetDirectoryName(javaw), "java.exe");
            if (!File.Exists(java)) java = javaw;
            var i = new ProcessStartInfo(java, "-jar \"" + Path.Combine(prism, @"jars\JavaCheck.jar") + "\"")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
            foreach (var v in new[] { "JAVA_TOOL_OPTIONS", "_JAVA_OPTIONS", "JDK_JAVA_OPTIONS", "CLASSPATH" }) i.EnvironmentVariables.Remove(v);
            try
            {
                using (var p = Process.Start(i))
                {
                    var saida = p.StandardOutput.ReadToEndAsync();
                    if (!p.WaitForExit(20000)) { p.Kill(); return false; }
                    return p.ExitCode == 0 && RespostaBoa(saida.Result);
                }
            }
            catch (System.ComponentModel.Win32Exception) { return false; } // não é um programa que abra aqui
        }

        public static bool RespostaBoa(string saida)
        {
            var l = saida.Split('\n').Select(x => x.Trim()).ToArray();
            return (l.Contains("os.arch=amd64") || l.Contains("os.arch=x86_64"))
                && l.Any(x => x == "java.version=" + Major || x.StartsWith("java.version=" + Major + "."));
        }

        // ---- Ajuste da instância ----

        static string LerEscolhido(string cfg)
        {
            var l = cfg.Split('\n').Select(x => x.Trim()).ToArray();
            var c = l.FirstOrDefault(x => x.StartsWith("JavaPath="));
            if (c == null || !l.Contains("OverrideJavaLocation=true")) return null;
            c = c.Substring(9).Trim('"');
            return c.Length == 0 ? null : c.Replace('/', '\\');
        }

        /// <summary>Grava o Java escolhido do jeito que o Prism grava.</summary>
        public static string Escolher(string cfg, string javaw)
        {
            var l = cfg.Replace("\r\n", "\n").Split('\n').Where(x => !x.StartsWith("JavaPath=") && !x.StartsWith("OverrideJavaLocation=")).ToList();
            int g = l.IndexOf("[General]");
            if (g < 0) { l.Insert(0, "[General]"); g = 0; }
            l.Insert(g + 1, "OverrideJavaLocation=true");
            l.Insert(g + 2, "JavaPath=\"" + javaw.Replace('\\', '/') + "\"");
            return string.Join("\n", l);
        }

        // ---- Baixar ----

        class Item { public string Destino, Url, Sha1; public long Tamanho; }

        void BaixarJava(Action<string, double> avisar)
        {
            avisar("Baixando o Java " + Major + "…", 0);
            var nome = "java" + Major;
            var indice = Mapa(Pegar(Lista + "index.json", null, null));
            var versao = Itens(indice["versions"]).FirstOrDefault(v => (string)v["version"] == nome);
            if (versao == null) throw new ErroJava("O Java " + Major + " não está na lista do Prism.");
            var runtimes = Itens(Mapa(Pegar(Lista + nome + ".json", (string)versao["sha256"], "sha256"))["runtimes"]);
            var rt = runtimes.FirstOrDefault(x => (string)x["runtimeOS"] == Sistema && (string)x["name"] == Nome && (string)x["downloadType"] == "manifest");
            if (rt == null) throw new ErroJava("Não há Java " + Major + " para este Windows na lista do Prism.");
            var soma = (Dictionary<string, object>)rt["checksum"];
            var arquivos = (Dictionary<string, object>)Mapa(Pegar((string)rt["url"], (string)soma["hash"], (string)soma["type"]))["files"];

            // O Prism só confere se o javaw.exe existe. Por isso a pasta final só aparece com tudo baixado e conferido.
            var parte = Proprio + ".baixando";
            if (Directory.Exists(Longo(parte))) Directory.Delete(Longo(parte), true);
            try
            {
                var fila = new Queue<Item>();
                foreach (var a in arquivos)
                {
                    var rel = a.Key.Replace('/', '\\');
                    if (rel.Length == 0 || rel.StartsWith(@"\") || rel.Contains(":") || rel.Split('\\').Any(x => x == ".." || x == "." || x == ""))
                        throw new ErroJava("Caminho inesperado na lista do Java: " + a.Key);
                    var m = (Dictionary<string, object>)a.Value;
                    var destino = Path.Combine(Longo(parte), rel);
                    if ((string)m["type"] == "directory") Directory.CreateDirectory(destino);
                    if ((string)m["type"] != "file") continue;
                    var raw = (Dictionary<string, object>)((Dictionary<string, object>)m["downloads"])["raw"];
                    fila.Enqueue(new Item { Destino = destino, Url = (string)raw["url"], Sha1 = (string)raw["sha1"], Tamanho = Convert.ToInt64(raw["size"]) });
                }
                BaixarTodos(fila, avisar);
                var novo = Path.Combine(parte, @"bin\javaw.exe");
                if (!File.Exists(novo) || !serve(novo)) throw new ErroJava("O Java baixado não abriu neste computador.");
                Mover(parte, Proprio);
            }
            finally { if (Directory.Exists(Longo(parte))) try { Directory.Delete(Longo(parte), true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }

        void BaixarTodos(Queue<Item> fila, Action<string, double> avisar)
        {
            long total = Math.Max(1, fila.Sum(i => i.Tamanho)), feito = 0;
            Exception erro = null;
            var trava = new object();
            var linhas = Enumerable.Range(0, 6).Select(n => new Thread(() =>
            {
                while (true)
                {
                    Item i;
                    lock (trava) { if (erro != null || fila.Count == 0) return; i = fila.Dequeue(); }
                    try
                    {
                        var d = Pegar(i.Url, i.Sha1, "sha1");
                        Directory.CreateDirectory(Path.GetDirectoryName(i.Destino));
                        File.WriteAllBytes(i.Destino, d);
                        lock (trava) { feito += i.Tamanho; avisar("Baixando o Java " + Major + "… " + feito * 100 / total + "%", (double)feito / total); }
                    }
                    catch (Exception e) { lock (trava) if (erro == null) erro = e; return; }
                }
            }) { IsBackground = true }).ToList();
            linhas.ForEach(t => t.Start());
            linhas.ForEach(t => t.Join());
            if (erro != null) throw new ErroJava("O Java não baixou: " + erro.Message);
        }

        byte[] Pegar(string url, string soma, string tipo)
        {
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != "https" || !Sites.Contains(u.Host)) throw new ErroJava("Endereço de download não permitido: " + url);
            byte[] d = null;
            for (int vez = 1; d == null; vez++)
                try { d = baixar(url); }
                catch (WebException) { if (vez == 3) throw; Thread.Sleep(1000 * vez); }
            if (soma == null) return d;
            using (var h = tipo == "sha256" ? (HashAlgorithm)SHA256.Create() : SHA1.Create())
                if (!BitConverter.ToString(h.ComputeHash(d)).Replace("-", "").Equals(soma, StringComparison.OrdinalIgnoreCase))
                    throw new ErroJava("Um arquivo do Java chegou com defeito.");
            return d;
        }

        static byte[] Baixar(string url)
        {
            ServicePointManager.DefaultConnectionLimit = Math.Max(ServicePointManager.DefaultConnectionLimit, 6);
            var r = (HttpWebRequest)WebRequest.Create(url);
            r.UserAgent = "CobbleCrashersLauncher"; r.Timeout = 30000; r.ReadWriteTimeout = 30000;
            using (var a = r.GetResponse()) using (var s = a.GetResponseStream()) using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); }
        }

        /// <summary>O antivírus pode segurar um arquivo recém-baixado por um instante.</summary>
        static void Mover(string de, string para)
        {
            for (int vez = 1; ; vez++)
                try
                {
                    if (Directory.Exists(Longo(para))) Directory.Delete(Longo(para), true); // sobra sem javaw.exe
                    Directory.Move(Longo(de), Longo(para));
                    return;
                }
                catch (IOException) { if (vez == 10) throw; Thread.Sleep(500); }
                catch (UnauthorizedAccessException) { if (vez == 10) throw; Thread.Sleep(500); }
        }

        static string Longo(string p) { return p.StartsWith(@"\\") ? p : @"\\?\" + Path.GetFullPath(p); }
        static IEnumerable<Dictionary<string, object>> Itens(object lista) { return ((IEnumerable)lista).Cast<Dictionary<string, object>>(); }
        static Dictionary<string, object> Mapa(byte[] json)
        {
            return (Dictionary<string, object>)new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(Encoding.UTF8.GetString(json));
        }
    }
}
