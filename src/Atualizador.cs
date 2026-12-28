using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace AstralLauncher
{
    public class ErroAtualizacao : Exception { public ErroAtualizacao(string m) : base(m) { } }

    public class InfoVersaoModpack
    {
        public string Versao = "";
        public string Arquivo = "CobbleCrashers.mrpack";
        public string Sha256 = "";
        public string Url = "";
        public long Tamanho;
        public string AtualizadoEm = "";
    }

    public class ResultadoVerificacao
    {
        public bool TemAtualizacao;
        public InfoVersaoModpack Local;
        public InfoVersaoModpack Remoto;
    }

    /// <summary>
    /// Consulta modpack/versao.json no GitHub e baixa a versão mais recente do .mrpack com conferência SHA-256.
    /// </summary>
    public class Atualizador
    {
        static readonly string[] HostsPermitidos =
        {
            "raw.githubusercontent.com",
            "github.com",
            "objects.githubusercontent.com",
            "release-assets.githubusercontent.com"
        };

        readonly string urlVersao;
        readonly string urlBase;
        readonly Func<string, Stream> baixar;

        public Atualizador() : this(Config.UrlVersaoModpack, Config.UrlBaseModpack, BaixarHttp) { }

        public Atualizador(string urlVersao, string urlBase, Func<string, Stream> baixar)
        {
            this.urlVersao = urlVersao;
            this.urlBase = urlBase;
            this.baixar = baixar;
        }

        public static InfoVersaoModpack LerJson(string json)
        {
            var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var m = ser.DeserializeObject(json) as Dictionary<string, object>;
            if (m == null) throw new ErroAtualizacao("Formato inválido em versao.json.");
            return new InfoVersaoModpack
            {
                Versao = Campo(m, "versao"),
                Arquivo = string.IsNullOrWhiteSpace(Campo(m, "arquivo")) ? "CobbleCrashers.mrpack" : Campo(m, "arquivo"),
                Sha256 = Campo(m, "sha256").ToLowerInvariant(),
                Url = Campo(m, "url"),
                Tamanho = m.ContainsKey("tamanho") ? Convert.ToInt64(m["tamanho"]) : 0,
                AtualizadoEm = Campo(m, "atualizadoEm")
            };
        }

        public static InfoVersaoModpack LerLocal(string caminhoVersaoJson)
        {
            if (!File.Exists(caminhoVersaoJson)) return null;
            try { return LerJson(File.ReadAllText(caminhoVersaoJson, Encoding.UTF8)); }
            catch (Exception) { return null; }
        }

        public InfoVersaoModpack ConsultarRemoto()
        {
            var sep = urlVersao.Contains("?") ? "&" : "?";
            var url = urlVersao + sep + "t=" + DateTime.UtcNow.Ticks;
            ValidarUrl(url);
            using (var s = baixar(url))
            using (var r = new StreamReader(s, Encoding.UTF8))
                return LerJson(r.ReadToEnd());
        }

        public ResultadoVerificacao Verificar(string pastaArquivos)
        {
            var pacoteLocal = Path.Combine(pastaArquivos, "pacote.mrpack");
            var versaoLocalPath = Path.Combine(pastaArquivos, "versao.json");
            var local = LerLocal(versaoLocalPath);
            var remoto = ConsultarRemoto();

            bool faltaArquivo = !File.Exists(pacoteLocal);
            bool mudou = faltaArquivo
                || local == null
                || !string.Equals(local.Sha256, remoto.Sha256, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(local.Versao, remoto.Versao, StringComparison.OrdinalIgnoreCase);

            // Se o arquivo existe e não tem versao.json salvo ainda, confere o SHA-256 real do arquivo local
            if (mudou && !faltaArquivo && !string.IsNullOrEmpty(remoto.Sha256))
            {
                if (string.Equals(CalcularSha256(pacoteLocal), remoto.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    SalvarLocal(versaoLocalPath, remoto);
                    local = remoto;
                    mudou = false;
                }
            }

            return new ResultadoVerificacao
            {
                TemAtualizacao = mudou,
                Local = local,
                Remoto = remoto
            };
        }

        public void BaixarAtualizacao(InfoVersaoModpack remoto, string pastaArquivos, Action<string, double> avisar)
        {
            if (remoto == null) throw new ErroAtualizacao("Informações de versão indisponíveis.");
            var url = string.IsNullOrWhiteSpace(remoto.Url)
                ? urlBase.TrimEnd('/') + "/" + Uri.EscapeDataString(remoto.Arquivo)
                : remoto.Url;
            ValidarUrl(url);

            Directory.CreateDirectory(pastaArquivos);
            var destino = Path.Combine(pastaArquivos, "pacote.mrpack");
            var parte = destino + ".baixando";
            var versaoPath = Path.Combine(pastaArquivos, "versao.json");

            try
            {
                avisar("Baixando atualização do modpack (v" + remoto.Versao + ")", 0);
                using (var de = baixar(url))
                using (var para = File.Create(parte))
                {
                    var buf = new byte[1 << 16];
                    long lido = 0; int n;
                    long total = Math.Max(1, remoto.Tamanho);
                    while ((n = de.Read(buf, 0, buf.Length)) > 0)
                    {
                        para.Write(buf, 0, n);
                        lido += n;
                        double prog = remoto.Tamanho > 0 ? Math.Min(1.0, (double)lido / total) : 0.5;
                        int pct = (int)(prog * 100);
                        avisar("Baixando modpack v" + remoto.Versao + (remoto.Tamanho > 0 ? " (" + pct + "%)" : ""), prog);
                    }
                }

                if (!string.IsNullOrEmpty(remoto.Sha256))
                {
                    avisar("Validando integridade do modpack", 1);
                    var hash = CalcularSha256(parte);
                    if (!string.Equals(hash, remoto.Sha256, StringComparison.OrdinalIgnoreCase))
                        throw new ErroAtualizacao("O modpack baixado falhou na conferência SHA-256. Tente novamente.");
                }

                if (File.Exists(destino)) File.Delete(destino);
                File.Move(parte, destino);
                SalvarLocal(versaoPath, remoto);
            }
            finally
            {
                if (File.Exists(parte)) try { File.Delete(parte); } catch (IOException) { }
            }
        }

        static void SalvarLocal(string caminho, InfoVersaoModpack info)
        {
            var ser = new JavaScriptSerializer();
            var obj = new Dictionary<string, object>
            {
                { "versao", info.Versao },
                { "arquivo", info.Arquivo },
                { "sha256", info.Sha256 },
                { "tamanho", info.Tamanho },
                { "atualizadoEm", info.AtualizadoEm }
            };
            if (!string.IsNullOrWhiteSpace(info.Url)) obj["url"] = info.Url;
            File.WriteAllText(caminho, ser.Serialize(obj), new UTF8Encoding(false));
        }

        public static string CalcularSha256(string arquivo)
        {
            using (var h = SHA256.Create())
            using (var s = File.OpenRead(arquivo))
                return BitConverter.ToString(h.ComputeHash(s)).Replace("-", "").ToLowerInvariant();
        }

        static void ValidarUrl(string url)
        {
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != "https" || !HostsPermitidos.Contains(u.Host, StringComparer.OrdinalIgnoreCase))
                throw new ErroAtualizacao("Endereço de atualização não permitido: " + url);
        }

        static string Campo(Dictionary<string, object> m, string chave)
        {
            return m.ContainsKey(chave) && m[chave] != null ? Convert.ToString(m[chave]).Trim() : "";
        }

        static Stream BaixarHttp(string url)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var r = (HttpWebRequest)WebRequest.Create(url);
            r.UserAgent = "CobbleCrashersLauncher/" + Config.Versao;
            r.Timeout = r.ReadWriteTimeout = 60000;
            r.Headers["Cache-Control"] = "no-cache";
            return r.GetResponse().GetResponseStream();
        }
    }
}
