using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace CobbleCrashers
{
    public class ErroPacote : Exception { public ErroPacote(string m) : base(m) { } }

    public class ArquivoRemoto
    {
        public string Caminho, Url, Sha512;
        public long Tamanho;
    }

    /// <summary>Lê um .mrpack e deixa a pasta do jogo igual a ele, sem apagar o que é do jogador.</summary>
    public class Pacote
    {
        const string Registro = ".cobblecrashers-instalado.json";
        const string OpcoesCompleta = ".cobblecrashers-texturas-completa.txt"; // só existe enquanto a light está em uso
        // Só copiados quando ainda não existem: depois da primeira vez são escolhas do jogador.
        static readonly string[] DoJogador = { "options.txt", "servers.dat" };
        static readonly string[] PastasPermitidas = { "mods/", "resourcepacks/", "config/", "shaderpacks/" };

        readonly string arquivo;
        readonly Func<string, Stream> baixar;
        public string Versao = "?";
        public readonly List<ArquivoRemoto> Remotos = new List<ArquivoRemoto>();

        /// <summary>Lê a light.txt: um pedaço de nome de arquivo por linha, # para comentário.</summary>
        public static string[] LerLight(string arquivo)
        {
            return File.ReadAllLines(arquivo, Encoding.UTF8).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("#")).ToArray();
        }

        /// <summary>O arquivo (ou a pasta do pacote de textura) está na lista da light?</summary>
        public static bool ForaDaLight(string caminho, string[] light)
        {
            var p = caminho.Split('/');
            return p.Length > 1 && (p[0] == "mods" || p[0] == "resourcepacks") && light.Any(l => p[1].IndexOf(l, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        public Pacote(string arquivo, Func<string, Stream> baixar)
        {
            this.arquivo = arquivo;
            this.baixar = baixar;
            using (var zip = ZipFile.OpenRead(arquivo))
            {
                var entrada = zip.GetEntry("modrinth.index.json");
                if (entrada == null) throw new ErroPacote("O pacote não tem a lista de arquivos.");
                using (var r = new StreamReader(entrada.Open(), Encoding.UTF8)) LerIndice(r.ReadToEnd());
            }
        }

        void LerIndice(string json)
        {
            var raiz = (Dictionary<string, object>)new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(json);
            Versao = Convert.ToString(raiz["versionId"]);
            foreach (Dictionary<string, object> f in (IEnumerable)raiz["files"])
            {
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

        /// <summary>Recusa caminhos que saiam da pasta do jogo.</summary>
        public static string Validar(string caminho)
        {
            var c = (caminho ?? "").Replace('\\', '/');
            bool ruim = c.Length == 0 || c.StartsWith("/") || c.Contains(":") || c.Split('/').Any(p => p == ".." || p == "." || p == "");
            if (ruim || !(DoJogador.Contains(c) || PastasPermitidas.Any(p => c.StartsWith(p, StringComparison.OrdinalIgnoreCase))))
                throw new ErroPacote("Caminho não permitido no pacote: " + caminho);
            return c;
        }

        /// <param name="avisar">texto e progresso de 0 a 1</param>
        /// <param name="light">o que fica de fora; nulo = versão completa</param>
        public void Sincronizar(string jogo, Action<string, double> avisar, string[] light = null)
        {
            var usar = Remotos.Where(a => light == null || !ForaDaLight(a.Caminho, light)).ToList();
            Directory.CreateDirectory(jogo);
            var agora = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            long total = Math.Max(1, usar.Sum(a => a.Tamanho)), feito = 0;
            foreach (var a in usar)
            {
                agora.Add(a.Caminho);
                var destino = Local(jogo, a.Caminho);
                avisar("Conferindo " + Path.GetFileName(a.Caminho), (double)feito / total);
                if (!Confere(destino, a)) Obter(a, destino, feito, total, avisar);
                feito += a.Tamanho;
            }

            avisar("Aplicando os arquivos do servidor", 1);
            using (var zip = ZipFile.OpenRead(arquivo))
                foreach (var e in zip.Entries)
                {
                    const string pre = "overrides/";
                    if (!e.FullName.StartsWith(pre) || e.FullName.EndsWith("/")) continue;
                    var rel = Validar(e.FullName.Substring(pre.Length));
                    if (light != null && ForaDaLight(rel, light)) continue;
                    var destino = Local(jogo, rel);
                    if (DoJogador.Contains(rel)) { if (File.Exists(destino)) continue; }
                    else agora.Add(rel);
                    if (!DoJogador.Contains(rel) && Igual(e, destino)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(destino));
                    e.ExtractToFile(destino, true);
                }

            GuardarTexturas(jogo, light != null);

            // Tira só o que este launcher instalou antes e que saiu do pacote (ex.: ccclient antigo).
            foreach (var velho in LerRegistro(jogo))
                if (!agora.Contains(velho)) File.Delete(Local(jogo, Validar(velho)));
            File.WriteAllText(Path.Combine(jogo, Registro), new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(agora.ToArray()));
        }

        /// <summary>
        /// Sem um mod, o Minecraft tira das opções o pacote de textura dele e não põe de volta.
        /// Guarda a lista ao entrar na light e a devolve ao voltar para a completa.
        /// </summary>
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
                if (!Confere(parte, a)) throw new ErroPacote("O arquivo " + Path.GetFileName(a.Caminho) + " chegou com defeito. Tente de novo.");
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

        static bool Igual(ZipArchiveEntry e, string destino)
        {
            var info = new FileInfo(destino);
            if (!info.Exists || info.Length != e.Length) return false;
            using (var a = e.Open()) using (var b = File.OpenRead(destino)) return Hash(a) == Hash(b);
        }

        static string Hash(Stream s)
        {
            using (var h = SHA512.Create()) return BitConverter.ToString(h.ComputeHash(s)).Replace("-", "").ToLowerInvariant();
        }

        // O prefixo \\?\ libera caminhos com mais de 260 letras, comuns no resource pack.
        static string Local(string jogo, string rel) { return @"\\?\" + Path.Combine(Path.GetFullPath(jogo), rel.Replace('/', '\\')); }

        static string[] LerRegistro(string jogo)
        {
            var f = Path.Combine(jogo, Registro);
            if (!File.Exists(f)) return new string[0];
            try { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<string[]>(File.ReadAllText(f)) ?? new string[0]; }
            catch (ArgumentException) { return new string[0]; }
        }
    }
}
