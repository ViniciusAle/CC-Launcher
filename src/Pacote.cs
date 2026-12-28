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
    /// preservando opções, servidores, mundos e mods extras do jogador.
    /// </summary>
    public class Pacote
    {
        const string Registro = ".cobblecrashers-instalado.json";
        // Só copiados quando ainda não existem: depois da primeira vez são escolhas do jogador.
        static readonly string[] DoJogador = { "options.txt", "servers.dat", "icon.png" };
        static readonly string[] PastasPermitidas = { "mods/", "resourcepacks/", "config/", "shaderpacks/", "datapacks/", "kubejs/", "cobblemon/", "showdown/" };

        readonly string arquivo;
        readonly Func<string, Stream> baixar;
        readonly bool ehMrpack;
        public string Versao = "?";
        public readonly List<ArquivoRemoto> Remotos = new List<ArquivoRemoto>();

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

        public static bool CaminhoPermitido(string caminho)
        {
            var c = (caminho ?? "").Replace('\\', '/');
            if (c.Length == 0 || c.StartsWith("/") || c.Contains(":") || c.Split('/').Any(p => p == ".." || p == "." || p == ""))
                return false;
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

        public void Sincronizar(string jogo, Action<string, double> avisar)
        {
            Directory.CreateDirectory(jogo);
            var agora = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (ehMrpack)
            {
                long total = Math.Max(1, Remotos.Sum(a => a.Tamanho)), feito = 0;
                foreach (var a in Remotos)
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
                    string relRaw = null;
                    if (ehMrpack)
                    {
                        if (e.FullName.StartsWith("overrides/")) relRaw = e.FullName.Substring("overrides/".Length);
                        else if (e.FullName.StartsWith("client-overrides/")) relRaw = e.FullName.Substring("client-overrides/".Length);
                        else continue;
                        relRaw = Validar(relRaw);
                    }
                    else
                    {
                        var norm = e.FullName.Replace('\\', '/');
                        if (norm.StartsWith("minecraft/", StringComparison.OrdinalIgnoreCase))
                            relRaw = norm.Substring("minecraft/".Length);
                        else
                            continue;
                        if (!CaminhoPermitido(relRaw)) continue;
                    }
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

                    if (ehMrpack || indice % 25 == 0 || e.Length > 512 * 1024)
                        avisar("Preparando modpack (" + indice + "/" + entradas.Count + ")", ehMrpack ? 1 : (double)feitoZip / totalZip);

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

            avisar("Finalizando arquivos do servidor", 1);
            foreach (var velho in LerRegistro(jogo))
                if (!agora.Contains(velho) && CaminhoPermitido(velho))
                {
                    var p = Local(jogo, velho);
                    if (File.Exists(p)) File.Delete(p);
                }
            File.WriteAllText(Path.Combine(jogo, Registro), new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(agora.ToArray()));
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
