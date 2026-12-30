using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace AstralLauncher
{
    public class ErroLog : Exception { public ErroLog(string m) : base(m) { } }

    /// <summary>
    /// Lê a log ativa do Minecraft/Freesm sem travar o arquivo em uso, remove credenciais (Velocity/login/tokens)
    /// localmente antes do envio e compartilha no mclo.gs (mesma API do Prism/Freesm).
    /// </summary>
    public static class Logs
    {
        const int MaxLinhas = 20000;
        const int MaxChars = 4 * 1024 * 1024;

        // Comandos de autenticação comuns em servidores com Velocity (nLogin, LimboAuth, AuthMe, OpeNLogin, etc.)
        static readonly Regex RxComandoAuth = new Regex(
            @"(?<![A-Za-z0-9_.:\\])(/(?:login|l|logar|entrar|register|reg|registrar|cadastrar|changepassword|changepass|changepw|cp|mudarsenha|trocarsenha|alterarsenha|unregister|unreg|password|pass|pw|senha|email|recovery|recuperar|2fa|totp|pin|codigo|code|verify|verificar|auth|limboauth|nlogin|authme|openlogin))\s+[^\r\n]+",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // Caso o jogador digite o comando de login/registro no chat esquecendo a barra "/"
        static readonly Regex RxChatSemBarra = new Regex(
            @"(\[CHAT\]\s*(?:<[^>]+>\s*)?(?:login|logar|register|registrar|cadastrar|changepassword|changepass|senha|password|pin|2fa|email)\s+)[^\r\n]+",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // Tokens de sessão / acesso do Minecraft, Microsoft, Freesm ou plugins
        static readonly Regex RxAccessTokenArg = new Regex(
            @"(--(?:accessToken|uuid|xuid)\s+)[^\s""'\r\n]+",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        static readonly Regex RxSessionToken = new Regex(
            @"(Session ID is\s+)[^\s\)\r\n]+",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        static readonly Regex RxChaveSensivel = new Regex(
            @"\b((?:access_?token|refresh_?token|auth_?token|client_?token|session_?token|password|passwd|senha|secret|api_?key|authorization|bearer)\s*[:=]\s*)[^\s,;""'\}\]\r\n]+",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        static readonly Regex RxEmail = new Regex(
            @"\b[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}\b",
            RegexOptions.Compiled);

        static readonly Regex RxPromptAuth = new Regex(
            @"(?:limboauth|nlogin|authme|openlogin|fastlogin|digite sua senha|insira sua senha|fa[çc]a login|fazer login|registre-se|cadastre-se|use /login|use /register|use /reg|enter your password|please login|please register|autentica[çc][ãa]o|credenciais|c[óo]digo de verifica[çc][ãa]o)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        static readonly Regex RxLinhaChat = new Regex(
            @"(\[CHAT\]\s*)(.+)$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>
        /// Remove localmente credenciais de login/registro do Velocity, senhas digitadas no chat e tokens de sessão
        /// antes que qualquer dado saia do computador do jogador.
        /// </summary>
        public static string SanitizarLog(string conteudo)
        {
            if (string.IsNullOrEmpty(conteudo)) return "";

            var linhas = conteudo.Replace("\r\n", "\n").Split('\n');
            var saida = new List<string>(linhas.Length);
            int janelaAuthRestante = 0;

            for (int i = 0; i < linhas.Length; i++)
            {
                var linha = linhas[i];

                if (RxPromptAuth.IsMatch(linha))
                    janelaAuthRestante = 6;

                bool eraComandoAuth = RxComandoAuth.IsMatch(linha);
                if (eraComandoAuth)
                    linha = RxComandoAuth.Replace(linha, "$1 [CREDENCIAIS REMOVIDAS]");

                linha = RxChatSemBarra.Replace(linha, "$1[CREDENCIAIS REMOVIDAS]");
                linha = RxAccessTokenArg.Replace(linha, "$1[TOKEN REMOVIDO]");
                linha = RxSessionToken.Replace(linha, "$1[TOKEN REMOVIDO]");
                linha = RxChaveSensivel.Replace(linha, "$1[REMOVIDO]");

                // Remove e-mails que apareçam em linhas de chat/autenticação
                if (janelaAuthRestante > 0 || linha.IndexOf("[CHAT]", StringComparison.OrdinalIgnoreCase) >= 0 || eraComandoAuth)
                    linha = RxEmail.Replace(linha, "[EMAIL REMOVIDO]");

                // Durante a janela logo após o pedido de login do Velocity, oculta mensagens de chat subsequentes
                // (protege caso o plugin aceite senha/código direto no chat sem comando)
                if (janelaAuthRestante > 0 && !RxPromptAuth.IsMatch(linha))
                {
                    if (RxLinhaChat.IsMatch(linha))
                    {
                        linha = RxLinhaChat.Replace(linha, "$1[MENSAGEM DE AUTENTICAÇÃO REMOVIDA]");
                    }
                    janelaAuthRestante--;
                }

                saida.Add(linha);
            }

            return string.Join("\n", saida);
        }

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

            return LimitarTamanho(SanitizarLog(principal));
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

        /// <summary>Sanitiza e envia o conteúdo para https://api.mclo.gs/1/log, retornando a URL pública (https://mclo.gs/...).</summary>
        public static string EnviarMclogs(string conteudo, Func<string, string, string> postJson = null)
        {
            if (string.IsNullOrWhiteSpace(conteudo))
                throw new ErroLog("A log está vazia e não pôde ser enviada.");

            var seguro = LimitarTamanho(SanitizarLog(conteudo));
            var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var payload = ser.Serialize(new Dictionary<string, object>
            {
                { "content", seguro },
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
