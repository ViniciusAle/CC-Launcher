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

    public class InfoArquivoRemoto
    {
        public bool Existe;
        public string Assinatura = "";
        public long Tamanho;
    }

    public class ResultadoBanner
    {
        public string CaminhoImagem;
        public string CaminhoVideo;
        public bool TemVideo { get { return !string.IsNullOrEmpty(CaminhoVideo) && File.Exists(CaminhoVideo); } }
    }

    /// <summary>
    /// Carrega o banner dinâmico do GitHub (vídeo arte/banner.mp4 ou imagem arte/banner.jpg)
    /// e o último vídeo do canal oficial do YouTube via RSS.
    /// </summary>
    public static class Midia
    {
        const long MaxVideoBytes = 60L * 1024 * 1024;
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

        public static bool EhVideoValido(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 12) return false;
            // MP4 / M4V / MOV (ISO Base Media box "ftyp" no offset 4)
            if (bytes[4] == (byte)'f' && bytes[5] == (byte)'t' && bytes[6] == (byte)'y' && bytes[7] == (byte)'p')
                return true;
            // WMV / ASF (30 26 B2 75 8E 66 CF 11)
            if (bytes[0] == 0x30 && bytes[1] == 0x26 && bytes[2] == 0xB2 && bytes[3] == 0x75
                && bytes[4] == 0x8E && bytes[5] == 0x66 && bytes[6] == 0xCF && bytes[7] == 0x11)
                return true;
            return false;
        }

        /// <summary>Retorna o caminho do vídeo em cache local se já baixado anteriormente.</summary>
        public static string LerVideoCache(string pastaArquivos)
        {
            var marcador = Path.Combine(pastaArquivos, "banner-video-atual.txt");
            if (!File.Exists(marcador)) return null;
            try
            {
                var nome = File.ReadAllText(marcador, Encoding.UTF8).Trim();
                if (string.IsNullOrEmpty(nome)) return null;
                var caminho = Path.Combine(pastaArquivos, Path.GetFileName(nome));
                return File.Exists(caminho) ? caminho : null;
            }
            catch (Exception) { return null; }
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

        /// <summary>
        /// Verifica no GitHub se existe arte/banner.mp4 (vídeo em loop) ou arte/banner.jpg (imagem).
        /// Usa HEAD + ETag para evitar baixar o mesmo vídeo repetidamente e alterna slots A/B para nunca travar arquivo em uso.
        /// </summary>
        public static ResultadoBanner AtualizarBannerMidia(
            string pastaArquivos,
            Func<string, InfoArquivoRemoto> consultarHead = null,
            Func<string, byte[]> baixar = null)
        {
            var headFn = consultarHead ?? ConsultarHead;
            var getFn = baixar ?? BaixarBytes;
            Directory.CreateDirectory(pastaArquivos);

            var resultado = new ResultadoBanner();
            var cacheImg = Path.Combine(pastaArquivos, "banner-cache.jpg");
            if (File.Exists(cacheImg)) resultado.CaminhoImagem = cacheImg;

            // 1. Atualiza imagem (poster/fallback ou banner principal quando não há vídeo)
            try
            {
                var urlImg = Config.UrlBanner + "?t=" + DateTime.UtcNow.Ticks;
                ValidarHost(urlImg, HostsBanner);
                var etagImgPath = Path.Combine(pastaArquivos, "banner-img-etag.txt");
                var headImg = headFn(urlImg);
                if (headImg != null && headImg.Existe)
                {
                    var etagSalvo = File.Exists(etagImgPath) ? File.ReadAllText(etagImgPath, Encoding.UTF8).Trim() : "";
                    bool precisaBaixarImg = !File.Exists(cacheImg)
                        || string.IsNullOrEmpty(headImg.Assinatura)
                        || !string.Equals(etagSalvo, headImg.Assinatura, StringComparison.Ordinal);
                    if (precisaBaixarImg)
                    {
                        var salvo = AtualizarBanner(pastaArquivos, getFn);
                        if (!string.IsNullOrEmpty(salvo))
                        {
                            resultado.CaminhoImagem = salvo;
                            if (!string.IsNullOrEmpty(headImg.Assinatura))
                                File.WriteAllText(etagImgPath, headImg.Assinatura, new UTF8Encoding(false));
                        }
                    }
                }
            }
            catch (Exception) { }

            // 2. Verifica se existe vídeo arte/banner.mp4 publicado no GitHub
            var marcadorAtual = Path.Combine(pastaArquivos, "banner-video-atual.txt");
            var etagVidPath = Path.Combine(pastaArquivos, "banner-video-etag.txt");
            var videoAtual = LerVideoCache(pastaArquivos);

            try
            {
                var urlVid = Config.UrlBannerVideo + "?t=" + DateTime.UtcNow.Ticks;
                ValidarHost(urlVid, HostsBanner);
                var headVid = headFn(urlVid);

                if (headVid != null && !headVid.Existe)
                {
                    // Não existe arte/banner.mp4 no GitHub -> volta para modo imagem
                    if (File.Exists(marcadorAtual)) try { File.Delete(marcadorAtual); } catch (IOException) { }
                    if (File.Exists(etagVidPath)) try { File.Delete(etagVidPath); } catch (IOException) { }
                    resultado.CaminhoVideo = null;
                    return resultado;
                }

                if (headVid != null && headVid.Existe && (headVid.Tamanho <= 0 || headVid.Tamanho <= MaxVideoBytes))
                {
                    var etagSalvo = File.Exists(etagVidPath) ? File.ReadAllText(etagVidPath, Encoding.UTF8).Trim() : "";
                    bool precisaBaixarVid = string.IsNullOrEmpty(videoAtual)
                        || string.IsNullOrEmpty(headVid.Assinatura)
                        || !string.Equals(etagSalvo, headVid.Assinatura, StringComparison.Ordinal);

                    if (!precisaBaixarVid)
                    {
                        resultado.CaminhoVideo = videoAtual;
                    }
                    else
                    {
                        var dadosVid = getFn(urlVid);
                        if (EhVideoValido(dadosVid))
                        {
                            // Alterna entre slot A e slot B para atualizar o vídeo sem erro de arquivo aberto no MediaElement
                            var nomeAtual = string.IsNullOrEmpty(videoAtual) ? "" : Path.GetFileName(videoAtual);
                            var novoNome = string.Equals(nomeAtual, "banner-cache-a.mp4", StringComparison.OrdinalIgnoreCase)
                                ? "banner-cache-b.mp4"
                                : "banner-cache-a.mp4";
                            var destino = Path.Combine(pastaArquivos, novoNome);
                            var temp = destino + ".tmp";
                            File.WriteAllBytes(temp, dadosVid);
                            if (File.Exists(destino)) try { File.Delete(destino); } catch (IOException) { }
                            File.Move(temp, destino);
                            File.WriteAllText(marcadorAtual, novoNome, new UTF8Encoding(false));
                            if (!string.IsNullOrEmpty(headVid.Assinatura))
                                File.WriteAllText(etagVidPath, headVid.Assinatura, new UTF8Encoding(false));
                            resultado.CaminhoVideo = destino;
                        }
                        else
                        {
                            resultado.CaminhoVideo = videoAtual;
                        }
                    }
                }
                else
                {
                    resultado.CaminhoVideo = videoAtual;
                }
            }
            catch (Exception)
            {
                // Sem internet ou erro temporário: mantém o cache local atual
                resultado.CaminhoVideo = videoAtual;
            }

            return resultado;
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

        static InfoArquivoRemoto ConsultarHead(string url)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var r = (HttpWebRequest)WebRequest.Create(url);
            r.Method = "HEAD";
            r.UserAgent = "CobbleCrashersLauncher/" + Config.Versao;
            r.Timeout = r.ReadWriteTimeout = 10000;
            r.Headers["Cache-Control"] = "no-cache";
            try
            {
                using (var resp = (HttpWebResponse)r.GetResponse())
                {
                    var etag = (resp.Headers["ETag"] ?? "").Trim();
                    var len = resp.ContentLength;
                    return new InfoArquivoRemoto
                    {
                        Existe = true,
                        Tamanho = len,
                        Assinatura = (etag + "|" + len).Trim('|')
                    };
                }
            }
            catch (WebException ex)
            {
                var http = ex.Response as HttpWebResponse;
                if (http != null && (http.StatusCode == HttpStatusCode.NotFound || http.StatusCode == HttpStatusCode.Gone))
                    return new InfoArquivoRemoto { Existe = false };
                throw;
            }
        }

        static byte[] BaixarBytes(string url)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var r = (HttpWebRequest)WebRequest.Create(url);
            r.UserAgent = "CobbleCrashersLauncher/" + Config.Versao;
            r.Timeout = r.ReadWriteTimeout = 45000;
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
