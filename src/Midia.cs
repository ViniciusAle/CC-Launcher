using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;
using System.Xml;

namespace AstralLauncher
{
    public class VideoYoutube
    {
        public string VideoId = "";
        public string Titulo = "";
        public string Url = "";
        public string ThumbLocal = "";
    }

    /// <summary>
    /// Carrega o banner dinâmico do GitHub (arte/banner.jpg) e o último vídeo do canal oficial do YouTube via RSS.
    /// </summary>
    public static class Midia
    {
        static readonly string[] HostsBanner = { "raw.githubusercontent.com", "github.com" };
        static readonly string[] HostsYoutube = { "www.youtube.com", "youtube.com", "i.ytimg.com" };

        public static bool EhImagemValida(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 12) return false;
            // JPEG (FF D8 FF)
            if (bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF) return true;
            // PNG (89 50 4E 47)
            if (bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47) return true;
            return false;
        }

        /// <summary>Baixa arte/banner.jpg do GitHub e salva em arquivos/banner-cache.jpg. Retorna o caminho salvo ou null.</summary>
        public static string AtualizarBanner(string pastaArquivos, Func<string, byte[]> baixar = null)
        {
            var url = Config.UrlBanner + "?t=" + DateTime.UtcNow.Ticks;
            ValidarHost(url, HostsBanner);
            var dados = (baixar ?? BaixarBytes)(url);
            if (!EhImagemValida(dados)) return null;

            Directory.CreateDirectory(pastaArquivos);
            var destino = Path.Combine(pastaArquivos, "banner-cache.jpg");
            var temp = destino + ".tmp";
            File.WriteAllBytes(temp, dados);
            if (File.Exists(destino)) File.Delete(destino);
            File.Move(temp, destino);
            return destino;
        }

        public static VideoYoutube LerCacheYoutube(string pastaArquivos)
        {
            var meta = Path.Combine(pastaArquivos, "yt-ultimo.json");
            var thumb = Path.Combine(pastaArquivos, "yt-thumb.jpg");
            if (!File.Exists(meta)) return null;
            try
            {
                var ser = new JavaScriptSerializer();
                var m = ser.DeserializeObject(File.ReadAllText(meta, Encoding.UTF8)) as Dictionary<string, object>;
                if (m == null) return null;
                var v = new VideoYoutube
                {
                    VideoId = Campo(m, "videoId"),
                    Titulo = Campo(m, "titulo"),
                    Url = Campo(m, "url"),
                    ThumbLocal = File.Exists(thumb) ? thumb : ""
                };
                return string.IsNullOrEmpty(v.VideoId) ? null : v;
            }
            catch (Exception) { return null; }
        }

        public static VideoYoutube AnalisarRssYoutube(string xml)
        {
            if (string.IsNullOrWhiteSpace(xml)) return null;
            var doc = new XmlDocument();
            doc.XmlResolver = null;
            doc.LoadXml(xml);

            var ns = new XmlNamespaceManager(doc.NameTable);
            ns.AddNamespace("a", "http://www.w3.org/2005/Atom");
            ns.AddNamespace("yt", "http://www.youtube.com/xml/schemas/2015");

            var entry = doc.SelectSingleNode("//a:entry", ns);
            if (entry == null) return null;

            var idNode = entry.SelectSingleNode("yt:videoId", ns);
            var titleNode = entry.SelectSingleNode("a:title", ns);
            var linkNode = entry.SelectSingleNode("a:link[@rel='alternate']/@href", ns) ?? entry.SelectSingleNode("a:link/@href", ns);

            var id = idNode != null ? idNode.InnerText.Trim() : "";
            var titulo = titleNode != null ? titleNode.InnerText.Trim() : "";
            if (string.IsNullOrEmpty(id)) return null;

            var url = linkNode != null && !string.IsNullOrWhiteSpace(linkNode.Value)
                ? linkNode.Value.Trim()
                : "https://www.youtube.com/watch?v=" + id;

            return new VideoYoutube
            {
                VideoId = id,
                Titulo = titulo,
                Url = url
            };
        }

        /// <summary>Busca o último vídeo publicado no canal oficial do YouTube e baixa sua miniatura em cache.</summary>
        public static VideoYoutube BuscarUltimoYoutube(string pastaArquivos, Func<string, byte[]> baixar = null)
        {
            var fn = baixar ?? BaixarBytes;
            ValidarHost(Config.UrlYoutubeRss, HostsYoutube);
            var rssBytes = fn(Config.UrlYoutubeRss);
            if (rssBytes == null || rssBytes.Length == 0) return null;

            var video = AnalisarRssYoutube(Encoding.UTF8.GetString(rssBytes));
            if (video == null) return null;

            Directory.CreateDirectory(pastaArquivos);
            var thumbPath = Path.Combine(pastaArquivos, "yt-thumb.jpg");
            var cacheAnterior = LerCacheYoutube(pastaArquivos);
            bool precisaThumb = !File.Exists(thumbPath) || cacheAnterior == null || !string.Equals(cacheAnterior.VideoId, video.VideoId, StringComparison.Ordinal);

            if (precisaThumb)
            {
                var urlThumb = "https://i.ytimg.com/vi/" + Uri.EscapeDataString(video.VideoId) + "/mqdefault.jpg";
                ValidarHost(urlThumb, HostsYoutube);
                var imgBytes = fn(urlThumb);
                if (EhImagemValida(imgBytes))
                {
                    var tmp = thumbPath + ".tmp";
                    File.WriteAllBytes(tmp, imgBytes);
                    if (File.Exists(thumbPath)) File.Delete(thumbPath);
                    File.Move(tmp, thumbPath);
                }
            }

            if (File.Exists(thumbPath)) video.ThumbLocal = thumbPath;

            var ser = new JavaScriptSerializer();
            var obj = new Dictionary<string, object>
            {
                { "videoId", video.VideoId },
                { "titulo", video.Titulo },
                { "url", video.Url }
            };
            File.WriteAllText(Path.Combine(pastaArquivos, "yt-ultimo.json"), ser.Serialize(obj), new UTF8Encoding(false));
            return video;
        }

        static void ValidarHost(string url, string[] hosts)
        {
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != "https" || !hosts.Contains(u.Host, StringComparer.OrdinalIgnoreCase))
                throw new InvalidOperationException("Host não permitido: " + url);
        }

        static string Campo(Dictionary<string, object> m, string k)
        {
            return m.ContainsKey(k) && m[k] != null ? Convert.ToString(m[k]).Trim() : "";
        }

        static byte[] BaixarBytes(string url)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var r = (HttpWebRequest)WebRequest.Create(url);
            r.UserAgent = "CobbleCrashersLauncher/" + Config.Versao;
            r.Timeout = r.ReadWriteTimeout = 15000;
            r.Headers["Cache-Control"] = "no-cache";
            using (var resp = r.GetResponse())
            using (var s = resp.GetResponseStream())
            using (var ms = new MemoryStream())
            {
                s.CopyTo(ms);
                return ms.ToArray();
            }
        }
    }
}
