using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

namespace AstralLauncher
{
    public class ErroLog : Exception { public ErroLog(string m) : base(m) { } }

    /// <summary>
    /// Lê a log ativa do Minecraft/Freesm sem travar o arquivo em uso e compartilha no mclo.gs (mesma API do Prism/Freesm).
    /// </summary>
    public static class Logs
    {
        const int MaxLinhas = 20000;
        const int MaxChars = 4 * 1024 * 1024;

        /// <summary>Lê um arquivo de log mesmo enquanto o Minecraft/Java está escrevendo nele.</summary>
        public static string LerTextoCompartilhado(string arquivo)
        {
            using (var fs = new FileStream(arquivo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var sr = new StreamReader(fs, Encoding.UTF8, true))
                return sr.ReadToEnd();
        }

        /// <summary>Encontra e lê a log mais relevante do jogo (latest.log, crash report recente ou FreesmLauncher-0.log).</summary>
        public static string ColetarLog(string pastaJogo, string pastaFreesm, DateTime inicioSessaoUtc)
        {
            var candidatos = new[]
            {
                Path.Combine(pastaJogo, "logs", "latest.log"),
                Path.Combine(pastaJogo, "logs", "debug.log"),
                Path.Combine(pastaFreesm, "FreesmLauncher-0.log")
            };

            string principal = null;
            foreach (var c in candidatos)
            {
                if (!File.Exists(c)) continue;
                try
                {
                    var txt = LerTextoCompartilhado(c);
                    if (!string.IsNullOrWhiteSpace(txt)) { principal = txt; break; }
                }
                catch (IOException) { }
            }

            // Se houver um crash-report gerado recentemente, inclui junto para facilitar o suporte
            var pastaCrash = Path.Combine(pastaJogo, "crash-reports");
            if (Directory.Exists(pastaCrash))
            {
                try
                {
                    var limite = inicioSessaoUtc > DateTime.MinValue ? inicioSessaoUtc.AddMinutes(-1) : DateTime.UtcNow.AddMinutes(-15);
                    var recente = Directory.GetFiles(pastaCrash, "crash-*.txt")
                        .Select(f => new FileInfo(f))
                        .Where(fi => fi.LastWriteTimeUtc >= limite)
                        .OrderByDescending(fi => fi.LastWriteTimeUtc)
                        .FirstOrDefault();
                    if (recente != null)
                    {
                        var crashTxt = LerTextoCompartilhado(recente.FullName);
                        if (!string.IsNullOrWhiteSpace(crashTxt))
                        {
                            principal = string.IsNullOrWhiteSpace(principal)
                                ? crashTxt
                                : principal.TrimEnd() + "\n\n================ CRASH REPORT (" + recente.Name + ") ================\n" + crashTxt;
                        }
                    }
                }
                catch (IOException) { }
            }

            if (string.IsNullOrWhiteSpace(principal))
                throw new ErroLog("Ainda não há log do jogo gerada para compartilhar. Aguarde alguns segundos e tente novamente.");

            return LimitarTamanho(principal);
        }

        public static string LimitarTamanho(string conteudo)
        {
            if (string.IsNullOrEmpty(conteudo)) return "";
            if (conteudo.Length > MaxChars)
                conteudo = "[... log cortada no início para caber no limite do mclo.gs ...]\n" + conteudo.Substring(conteudo.Length - MaxChars);

            var linhas = conteudo.Split('\n');
            if (linhas.Length > MaxLinhas)
                conteudo = "[... log cortada no início para caber no limite do mclo.gs ...]\n" + string.Join("\n", linhas, linhas.Length - MaxLinhas, MaxLinhas);

            return conteudo;
        }

        /// <summary>Envia o conteúdo para https://api.mclo.gs/1/log e retorna a URL pública (https://mclo.gs/...).</summary>
        public static string EnviarMclogs(string conteudo, Func<string, string, string> postJson = null)
        {
            if (string.IsNullOrWhiteSpace(conteudo))
                throw new ErroLog("A log está vazia e não pôde ser enviada.");

            var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var payload = ser.Serialize(new Dictionary<string, object>
            {
                { "content", LimitarTamanho(conteudo) },
                { "source", "CobbleCrashersLauncher" }
            });

            var respTexto = (postJson ?? PostarJson)(Config.UrlMclogs, payload);
            var resp = ser.DeserializeObject(respTexto) as Dictionary<string, object>;
            if (resp == null)
                throw new ErroLog("Resposta inválida do servidor mclo.gs.");

            bool ok = resp.ContainsKey("success") && Convert.ToBoolean(resp["success"]);
            var url = resp.ContainsKey("url") && resp["url"] != null ? Convert.ToString(resp["url"]).Trim() : "";
            if (!ok || string.IsNullOrEmpty(url))
            {
                var err = resp.ContainsKey("error") && resp["error"] != null ? Convert.ToString(resp["error"]) : "Falha ao enviar a log.";
                throw new ErroLog("O mclo.gs recusou a log: " + err);
            }

            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != "https" || !u.Host.EndsWith("mclo.gs", StringComparison.OrdinalIgnoreCase))
                throw new ErroLog("Link retornado pelo mclo.gs é inválido.");

            return url;
        }

        static string PostarJson(string url, string json)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var r = (HttpWebRequest)WebRequest.Create(url);
            r.Method = "POST";
            r.ContentType = "application/json; charset=utf-8";
            r.Accept = "application/json";
            r.UserAgent = "CobbleCrashersLauncher/" + Config.Versao;
            r.Timeout = r.ReadWriteTimeout = 30000;

            var bytes = Encoding.UTF8.GetBytes(json);
            r.ContentLength = bytes.Length;
            using (var req = r.GetRequestStream())
                req.Write(bytes, 0, bytes.Length);

            using (var resp = r.GetResponse())
            using (var s = resp.GetResponseStream())
            using (var sr = new StreamReader(s, Encoding.UTF8))
                return sr.ReadToEnd();
        }
    }
}
