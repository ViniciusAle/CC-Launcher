using System;

namespace AstralLauncher
{
    /// <summary>Identidade e nomes centralizados do launcher Cobble Crashers baseado no Freesm Launcher.</summary>
    public static class Config
    {
        public const string Nome = "Cobble Crashers";
        public const string Empresa = "Cobble Crashers";
        public const string Descricao = "Launcher oficial do servidor Cobble Crashers";
        public const string PastaInstalacao = "CobbleCrashers";
        public const string Exe = "Cobble Crashers.exe";
        public const string Versao = "1.3.0";

        /// <summary>Substitui referências a Freesm Launcher no título de janelas pelo nome CobbleCrashers.</summary>
        public static string NormalizarTituloJanela(string titulo)
        {
            if (string.IsNullOrEmpty(titulo)) return titulo;
            var t = System.Text.RegularExpressions.Regex.Replace(
                titulo,
                @"Freesm\s+Launcher(?:\s+[A-Za-z]+\s+\d+(?:\.\d+)+)?",
                "CobbleCrashers",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            t = System.Text.RegularExpressions.Regex.Replace(t, @"FreesmLauncher", "CobbleCrashers", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (t.StartsWith("Settings - ", StringComparison.OrdinalIgnoreCase))
                t = "Configurações - " + t.Substring("Settings - ".Length);
            while (t.Contains("CobbleCrashers - CobbleCrashers"))
                t = t.Replace("CobbleCrashers - CobbleCrashers", "CobbleCrashers");
            return t;
        }

        // Única instância / modpack gerenciado por padrão no Freesm Launcher
        public const string Instancia = "cobblecrashers";
        public const string NomeModpack = "Cobble Crashers";
        public const string SubtituloModpack = "SERVIDOR COBBLE CRASHERS • MINECRAFT 1.21.1 NEOFORGE";

        // Repositório GitHub de onde o launcher verifica e baixa atualizações do .mrpack e o banner principal
        public const string UrlVersaoModpack = "https://raw.githubusercontent.com/ViniciusAle/CC-Launcher/main/modpack/versao.json";
        public const string UrlBaseModpack = "https://raw.githubusercontent.com/ViniciusAle/CC-Launcher/main/modpack/";
        public const string UrlBanner = "https://raw.githubusercontent.com/ViniciusAle/CC-Launcher/main/arte/banner.jpg";
        public const string UrlBannerVideo = "https://raw.githubusercontent.com/ViniciusAle/CC-Launcher/main/arte/banner.mp4";

        // Redes sociais oficiais do servidor Cobble Crashers e envio de log
        public const string UrlDiscord = "https://discord.gg/FKX7Z7MVkN";
        public const string UrlYoutube = "https://www.youtube.com/@CobbleCrashers";
        public const string UrlYoutubeRss = "https://www.youtube.com/feeds/videos.xml?channel_id=UC1ZoQ2dMYvXFQ7L4rkQJRtQ";
        public const string UrlInstagram = "https://www.instagram.com/cobblecrashers/";
        public const string UrlMclogs = "https://api.mclo.gs/1/log";

        // Base Freesm Launcher portátil
        public const string PastaFreesm = "freesm";
        public const string ExeFreesm = "freesmlauncher.exe";
        public const string ProcessoFreesm = "freesmlauncher";
        public const string ConfigFreesm = "freesmlauncher.cfg";
        public const string EnvDataDirFreesm = "FREESMLAUNCHER_DATA_DIR";
        public const string EnvJavaPathsFreesm = "FREESMLAUNCHER_JAVA_PATHS";

        // Java exigido pelo Minecraft 1.21.1 NeoForge
        public const int JavaMajor = 21;
        public const string JavaRuntimeNome = "java-runtime-delta";
    }
}
