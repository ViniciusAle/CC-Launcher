using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace AstralLauncher
{
    public class ErroPacote : Exception { public ErroPacote(string m) : base(m) { } }

    public class ArquivoRemoto
    {
        public string Caminho, Url, Sha512;
        public long Tamanho;
    }

    /// <summary>
    /// Sincroniza o modpack único a partir de um .mrpack (Modrinth) ou de um .zip de instância (Prism/Freesm),
    /// suportando Versão Light (desativa mods listados em light.txt, como o Punchy) e preservando escolhas do jogador.
    /// </summary>
    public class Pacote
    {
        const string Registro = ".cobblecrashers-instalado.json";
        const string OpcoesCompleta = ".cobblecrashers-texturas-completa.txt";
        // Só copiados quando ainda não existem: depois da primeira vez são escolhas do jogador.
        static readonly string[] DoJogador = { "options.txt", "servers.dat", "icon.png" };
        static readonly string[] PastasPermitidas = { "mods/", "resourcepacks/", "config/", "shaderpacks/", "datapacks/", "kubejs/", "cobblemon/", "showdown/" };

        readonly string arquivo;
        readonly Func<string, Stream> baixar;
        readonly bool ehMrpack;
        public string Versao = "?";
        public readonly List<ArquivoRemoto> Remotos = new List<ArquivoRemoto>();

        /// <summary>Lê a light.txt: um pedaço de nome de arquivo por linha, # para comentário.</summary>
        public static string[] LerLight(string caminho)
        {
            if (!File.Exists(caminho)) return new string[0];
            return File.ReadAllLines(caminho, Encoding.UTF8)
                .Select(l => l.Trim())
                .Where(l => l.Length > 0 && !l.StartsWith("#"))
                .ToArray();
        }

        /// <summary>O arquivo (ou pacote de textura) está na lista de desligados da Versão Light?</summary>
        public static bool ForaDaLight(string caminho, string[] light)
        {
            if (light == null || light.Length == 0) return false;
            var p = caminho.Split('/');
            return p.Length > 1
                && (string.Equals(p[0], "mods", StringComparison.OrdinalIgnoreCase) || string.Equals(p[0], "resourcepacks", StringComparison.OrdinalIgnoreCase))
                && light.Any(l => p[1].IndexOf(l, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        public Pacote(string arquivo, Func<string, Stream> baixar)
        {
            this.arquivo = arquivo;
            this.baixar = baixar;
            using (var zip = ZipFile.OpenRead(arquivo))
            {
                var entrada = zip.GetEntry("modrinth.index.json");
                if (entrada != null)
                {
                    ehMrpack = true;
                    using (var r = new StreamReader(entrada.Open(), Encoding.UTF8)) LerIndice(r.ReadToEnd());
                }
                else
                {
                    ehMrpack = false;
                    Versao = "zip";
                }
            }
        }

        void LerIndice(string json)
        {
            var raiz = (Dictionary<string, object>)new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(json);
            Versao = Convert.ToString(raiz["versionId"]);
            foreach (Dictionary<string, object> f in (IEnumerable)raiz["files"])
            {
                var env = f.ContainsKey("env") ? f["env"] as Dictionary<string, object> : null;
                if (env != null && env.ContainsKey("client") && string.Equals(Convert.ToString(env["client"]), "unsupported", StringComparison.OrdinalIgnoreCase))
                    continue;
                var hashes = (Dictionary<string, object>)f["hashes"];
                var url = Convert.ToString(((IEnumerable)f["downloads"]).Cast<object>().First());
                Uri uri;
                if (!Uri.TryCreate(url, UriKind.Absolute, out uri) || uri.Scheme != "https" || uri.Host != "cdn.modrinth.com")
                    throw new ErroPacote("Endereço de download não permitido: " + url);
                Remotos.Add(new ArquivoRemoto
                {
                    Caminho = Validar(Convert.ToString(f["path"])),
                    Url = url,
                    Sha512 = Convert.ToString(hashes["sha512"]).ToLowerInvariant(),
                    Tamanho = Convert.ToInt64(f["fileSize"])
                });
            }
        }

        static bool CaminhoSeguro(string c)
        {
            return c.Length > 0 && !c.StartsWith("/") && !c.Contains(":") && !c.Split('/').Any(p => p == ".." || p == "." || p == "");
        }

        public static bool CaminhoPermitido(string caminho)
        {
            var c = (caminho ?? "").Replace('\\', '/');
            if (!CaminhoSeguro(c)) return false;
            return DoJogador.Contains(c, StringComparer.OrdinalIgnoreCase)
                || PastasPermitidas.Any(p => c.StartsWith(p, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Recusa caminhos que saiam da pasta do jogo.</summary>
        public static string Validar(string caminho)
        {
            var c = (caminho ?? "").Replace('\\', '/');
            if (!CaminhoPermitido(c))
                throw new ErroPacote("Caminho não permitido no modpack: " + caminho);
            return c;
        }

        public void Sincronizar(string jogo, Action<string, double> avisar, string[] light = null)
        {
            Directory.CreateDirectory(jogo);
            var agora = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (ehMrpack)
            {
                var usar = Remotos.Where(a => !ForaDaLight(a.Caminho, light)).ToList();
                long total = Math.Max(1, usar.Sum(a => a.Tamanho)), feito = 0;
                foreach (var a in usar)
                {
                    agora.Add(a.Caminho);
                    var destino = Local(jogo, a.Caminho);
                    avisar("Conferindo " + Path.GetFileName(a.Caminho), (double)feito / total);
                    if (!Confere(destino, a)) Obter(a, destino, feito, total, avisar);
                    feito += a.Tamanho;
                }
            }

            using (var zip = ZipFile.OpenRead(arquivo))
            {
                var entradas = new List<Tuple<ZipArchiveEntry, string>>();
                foreach (var e in zip.Entries)
                {
                    if (e.FullName.EndsWith("/")) continue;
                    var norm = e.FullName.Replace('\\', '/');
                    string relRaw = null;
                    if (ehMrpack)
                    {
                        if (norm.StartsWith("overrides/", StringComparison.OrdinalIgnoreCase)) relRaw = norm.Substring("overrides/".Length);
                        else if (norm.StartsWith("client-overrides/", StringComparison.OrdinalIgnoreCase)) relRaw = norm.Substring("client-overrides/".Length);
                        else continue;
                    }
                    else
                    {
                        if (norm.StartsWith("minecraft/", StringComparison.OrdinalIgnoreCase)) relRaw = norm.Substring("minecraft/".Length);
                        else continue;
                    }
                    if (!CaminhoSeguro(relRaw)) throw new ErroPacote("Caminho não permitido no modpack: " + e.FullName);
                    if (!CaminhoPermitido(relRaw)) continue; // ignora arquivos pessoais/cache (saves, screenshots, .mixin.out, etc.)
                    if (ForaDaLight(relRaw, light)) continue;
                    entradas.Add(Tuple.Create(e, relRaw));
                }

                long totalZip = Math.Max(1, entradas.Sum(x => x.Item1.Length));
                long feitoZip = 0;
                int indice = 0;
                foreach (var par in entradas)
                {
                    var e = par.Item1;
                    var rel = par.Item2;
                    indice++;
                    var destino = Local(jogo, rel);
                    bool doJogador = DoJogador.Contains(rel, StringComparer.OrdinalIgnoreCase);
                    if (doJogador)
                    {
                        if (File.Exists(destino)) { feitoZip += e.Length; continue; }
                    }
                    else
                    {
                        agora.Add(rel);
                    }

                    if (indice % 25 == 0 || e.Length > 512 * 1024)
                        avisar("Aplicando arquivos do servidor (" + indice + "/" + entradas.Count + ")", ehMrpack ? 1 : (double)feitoZip / totalZip);

                    if (!doJogador && IgualRapido(e, destino))
                    {
                        feitoZip += e.Length;
                        continue;
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(destino));
                    e.ExtractToFile(destino, true);
                    feitoZip += e.Length;
                }
            }

            GuardarTexturas(jogo, light != null && light.Length > 0);

            avisar("Finalizando preparação do modpack", 1);
            foreach (var velho in LerRegistro(jogo))
                if (!agora.Contains(velho) && CaminhoPermitido(velho))
                {
                    var p = Local(jogo, velho);
                    if (File.Exists(p)) File.Delete(p);
                }
            File.WriteAllText(Path.Combine(jogo, Registro), new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(agora.ToArray()));
        }

        static void GuardarTexturas(string jogo, bool light)
        {
            const string chave = "resourcePacks:";
            var opcoes = Path.Combine(jogo, "options.txt");
            var guardado = Path.Combine(jogo, OpcoesCompleta);
            if (light == File.Exists(guardado) || !File.Exists(opcoes)) return;
            var linhas = File.ReadAllLines(opcoes, Encoding.UTF8).ToList();
            int i = linhas.FindIndex(l => l.StartsWith(chave));
            if (light) { File.WriteAllText(guardado, i < 0 ? "" : linhas[i]); return; }
            var antes = File.ReadAllText(guardado);
            if (antes.StartsWith(chave))
            {
                if (i < 0) linhas.Add(antes); else linhas[i] = antes;
                File.WriteAllLines(opcoes, linhas);
            }
            File.Delete(guardado);
        }

        void Obter(ArquivoRemoto a, string destino, long feito, long total, Action<string, double> avisar)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destino));
            var parte = destino + ".baixando";
            try
            {
                using (var de = baixar(a.Url))
                using (var para = File.Create(parte))
                {
                    var buf = new byte[1 << 16];
                    long lido = 0; int n;
                    while ((n = de.Read(buf, 0, buf.Length)) > 0)
                    {
                        lido += n;
                        if (lido > a.Tamanho) break;
                        para.Write(buf, 0, n);
                        avisar("Baixando " + Path.GetFileName(a.Caminho), (double)(feito + lido) / total);
                    }
                }
                if (!Confere(parte, a)) throw new ErroPacote("O arquivo " + Path.GetFileName(a.Caminho) + " chegou corrompido. Tente novamente.");
                if (File.Exists(destino)) File.Delete(destino);
                File.Move(parte, destino);
            }
            finally { if (File.Exists(parte)) File.Delete(parte); }
        }

        static bool Confere(string caminho, ArquivoRemoto a)
        {
            var info = new FileInfo(caminho);
            if (!info.Exists || info.Length != a.Tamanho) return false;
            using (var f = File.OpenRead(caminho)) return Hash(f) == a.Sha512;
        }

        static bool IgualRapido(ZipArchiveEntry e, string destino)
        {
            var info = new FileInfo(destino);
            if (!info.Exists || info.Length != e.Length) return false;
            using (var a = e.Open()) using (var b = File.OpenRead(destino)) return Hash(a) == Hash(b);
        }

        static string Hash(Stream s)
        {
            using (var h = SHA512.Create()) return BitConverter.ToString(h.ComputeHash(s)).Replace("-", "").ToLowerInvariant();
        }

        static string Local(string jogo, string rel)
        {
            var p = Path.Combine(Path.GetFullPath(jogo), rel.Replace('/', '\\'));
            return p.Length >= 240 && !p.StartsWith(@"\\") ? @"\\?\" + p : p;
        }

        static string[] LerRegistro(string jogo)
        {
            var f = Path.Combine(jogo, Registro);
            if (!File.Exists(f)) return new string[0];
            try { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<string[]>(File.ReadAllText(f)) ?? new string[0]; }
            catch (ArgumentException) { return new string[0]; }
        }
    }
}
