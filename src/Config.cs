namespace AstralLauncher
{
    /// <summary>Identidade e nomes centralizados do launcher Cobble Crashers baseado no Freesm Launcher.</summary>
    public static class Config
    {
        public const string Nome = "Cobble Crashers";
        public const string PastaInstalacao = "CobbleCrashers";
        public const string Exe = "Cobble Crashers.exe";
        public const string Versao = "1.0.0";

        // Única instância / modpack gerenciado por padrão no Freesm Launcher
        public const string Instancia = "cobblecrashers";
        public const string NomeModpack = "Cobble Crashers";
        public const string SubtituloModpack = "SERVIDOR COBBLE CRASHERS • MINECRAFT 1.21.1 NEOFORGE";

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
