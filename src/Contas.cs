using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace AstralLauncher
{
    public class ErroConta : Exception { public ErroConta(string m) : base(m) { } }

    public class InfoContaOficial
    {
        public string Nick = "";
        public string Tipo = "";
    }

    /// <summary>
    /// Integração com o accounts.json (formato V3) do Freesm Launcher para contas offline e detecção de conta oficial.
    /// Preserva integralmente contas Microsoft (MSA), Ely.by e Custom já salvas pelo jogador.
    /// </summary>
    public static class Contas
    {
        static readonly Regex NickValido = new Regex("^[A-Za-z0-9_]{3,16}$", RegexOptions.Compiled);

        /// <summary>
        /// Retorna a conta oficial logada (Microsoft/Ely.by/Custom) no accounts.json do Freesm, ou null se estiver jogando apenas offline.
        /// Prioriza a conta marcada como ativa; se existir uma conta oficial cadastrada, retorna seu nick para bloquear o campo offline.
        /// </summary>
        public static InfoContaOficial ObterOficial(string caminhoAccountsJson)
        {
            if (string.IsNullOrEmpty(caminhoAccountsJson) || !File.Exists(caminhoAccountsJson)) return null;
            try
            {
                var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                var raiz = ser.DeserializeObject(File.ReadAllText(caminhoAccountsJson, Encoding.UTF8)) as Dictionary<string, object>;
                if (raiz == null || !raiz.ContainsKey("accounts") || !(raiz["accounts"] is IEnumerable)) return null;

                InfoContaOficial primeiraOficial = null;
                foreach (var item in (IEnumerable)raiz["accounts"])
                {
                    var obj = item as Dictionary<string, object>;
                    if (obj == null) continue;
                    var tipo = obj.ContainsKey("type") && obj["type"] != null ? Convert.ToString(obj["type"]).Trim() : "";
                    if (string.IsNullOrEmpty(tipo) || string.Equals(tipo, "Offline", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var perfil = obj.ContainsKey("profile") ? obj["profile"] as Dictionary<string, object> : null;
                    var nome = perfil != null && perfil.ContainsKey("name") && perfil["name"] != null ? Convert.ToString(perfil["name"]).Trim() : "";
                    if (string.IsNullOrEmpty(nome)) continue;

                    var info = new InfoContaOficial { Nick = nome, Tipo = tipo };
                    bool ativa = obj.ContainsKey("active") && Convert.ToBoolean(obj["active"]);
                    if (ativa) return info;
                    if (primeiraOficial == null) primeiraOficial = info;
                }
                return primeiraOficial;
            }
            catch (Exception) { return null; }
        }

        public static string ValidarNick(string nick)
        {
            var limpo = (nick ?? "").Trim();
            if (limpo.Length == 0) return "";
            if (!NickValido.IsMatch(limpo))
                throw new ErroConta("O nick offline deve ter de 3 a 16 caracteres (apenas letras, números e _).");
            return limpo;
        }

        /// <summary>Mesmo algoritmo UUID v3 usado pelo Minecraft e por MinecraftAccount::uuidFromUsername no Freesm.</summary>
        public static string UuidOffline(string nick)
        {
            using (var md5 = MD5.Create())
            {
                var hash = md5.ComputeHash(Encoding.UTF8.GetBytes("OfflinePlayer:" + nick));
                hash[6] = (byte)((hash[6] & 0x0f) | 0x30); // versão 3
                hash[8] = (byte)((hash[8] & 0x3f) | 0x80); // variante IETF
                return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
            }
        }

        /// <summary>
        /// Garante que exista uma conta com esse nick no accounts.json do Freesm para abrir sem diálogos.
        /// Nunca apaga nem sobrescreve contas Microsoft/Ely.by/Custom existentes.
        /// </summary>
        public static void GarantirOffline(string caminhoAccountsJson, string nick)
        {
            nick = ValidarNick(nick);
            if (nick.Length == 0) return;

            var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            Dictionary<string, object> raiz = null;
            if (File.Exists(caminhoAccountsJson))
            {
                try { raiz = ser.DeserializeObject(File.ReadAllText(caminhoAccountsJson, Encoding.UTF8)) as Dictionary<string, object>; }
                catch (ArgumentException) { raiz = null; }
            }

            if (raiz == null || !raiz.ContainsKey("accounts") || !(raiz["accounts"] is IEnumerable))
            {
                raiz = new Dictionary<string, object>
                {
                    { "formatVersion", 3 },
                    { "accounts", new ArrayList() }
                };
            }
            else
            {
                raiz["formatVersion"] = 3;
            }

            var lista = new List<Dictionary<string, object>>();
            bool temAtiva = false;
            bool jaExiste = false;
            foreach (var item in (IEnumerable)raiz["accounts"])
            {
                var obj = item as Dictionary<string, object>;
                if (obj == null) continue;
                lista.Add(obj);
                if (obj.ContainsKey("active") && Convert.ToBoolean(obj["active"])) temAtiva = true;
                var perfil = obj.ContainsKey("profile") ? obj["profile"] as Dictionary<string, object> : null;
                var nome = perfil != null && perfil.ContainsKey("name") ? Convert.ToString(perfil["name"]) : null;
                if (string.Equals(nome, nick, StringComparison.Ordinal)) jaExiste = true;
            }

            if (jaExiste) return;

            var agora = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
            var nova = new Dictionary<string, object>
            {
                { "type", "Offline" },
                { "entitlement", new Dictionary<string, object> { { "canPlayMinecraft", true }, { "ownsMinecraft", true } } },
                { "profile", new Dictionary<string, object>
                    {
                        { "capes", new object[0] },
                        { "id", UuidOffline(nick) },
                        { "name", nick },
                        { "skin", new Dictionary<string, object> { { "id", "" }, { "url", "" }, { "variant", "" } } }
                    }
                },
                { "ygg", new Dictionary<string, object>
                    {
                        { "extra", new Dictionary<string, object> { { "clientToken", Guid.NewGuid().ToString("N") }, { "userName", nick } } },
                        { "iat", agora },
                        { "token", "0" }
                    }
                }
            };
            if (!temAtiva) nova["active"] = true;

            lista.Add(nova);
            raiz["accounts"] = lista;
            Directory.CreateDirectory(Path.GetDirectoryName(caminhoAccountsJson));
            File.WriteAllText(caminhoAccountsJson, ser.Serialize(raiz), new UTF8Encoding(false));
        }
    }
}
