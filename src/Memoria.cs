using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace AstralLauncher
{
    /// <summary>Lê e grava a memória RAM máxima do modpack no freesmlauncher.cfg, com limite seguro para o PC.</summary>
    public static class Memoria
    {
        public const int MinimoGb = 2;
        public const int PadraoGb = 6;
        public const int TetoGb = 16;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        /// <summary>Total aproximado de RAM física instalada no computador, em GB.</summary>
        public static int TotalSistemaGb()
        {
            try
            {
                var st = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)) };
                if (GlobalMemoryStatusEx(ref st) && st.ullTotalPhys > 0)
                    return Math.Max(4, (int)Math.Round(st.ullTotalPhys / (1024.0 * 1024.0 * 1024.0)));
            }
            catch (Exception) { }
            return 8;
        }

        /// <summary>Limite seguro para o Minecraft (reserva pelo menos 2 GB para o Windows).</summary>
        public static int MaximoSeguroGb(int totalSistemaGb)
        {
            return Math.Max(MinimoGb, Math.Min(TetoGb, totalSistemaGb - 2));
        }

        public static int LimitarGb(int gb, int maximoGb)
        {
            var max = Math.Max(MinimoGb, maximoGb);
            if (gb < MinimoGb) return MinimoGb;
            if (gb > max) return max;
            return gb;
        }

        public static int LerGb(string cfgPath, int maximoGb)
        {
            if (!File.Exists(cfgPath)) return LimitarGb(PadraoGb, maximoGb);
            try
            {
                foreach (var linha in File.ReadAllLines(cfgPath, Encoding.UTF8))
                {
                    var t = linha.Trim();
                    if (!t.StartsWith("MaxMemAlloc=", StringComparison.OrdinalIgnoreCase)) continue;
                    int mb;
                    if (int.TryParse(t.Substring("MaxMemAlloc=".Length).Trim(), out mb) && mb >= 1024)
                        return LimitarGb((int)Math.Round(mb / 1024.0), maximoGb);
                }
            }
            catch (IOException) { }
            return LimitarGb(PadraoGb, maximoGb);
        }

        public static void SalvarGb(string cfgPath, string instanceCfgPath, int gb, int maximoGb)
        {
            gb = LimitarGb(gb, maximoGb);
            int maxMb = gb * 1024;
            int minMb = Math.Min(1024, maxMb);

            AtualizarChaves(cfgPath, new[]
            {
                Tuple.Create("MinMemAlloc", minMb.ToString()),
                Tuple.Create("MaxMemAlloc", maxMb.ToString())
            });

            // Garante que a instância única use a RAM global escolhida no launcher
            if (!string.IsNullOrEmpty(instanceCfgPath) && File.Exists(instanceCfgPath))
            {
                AtualizarChaves(instanceCfgPath, new[]
                {
                    Tuple.Create("OverrideMemory", "false")
                });
            }
        }

        static void AtualizarChaves(string caminho, Tuple<string, string>[] pares)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(caminho));
            var linhas = File.Exists(caminho) ? File.ReadAllLines(caminho, Encoding.UTF8).ToList() : new System.Collections.Generic.List<string>();
            int idxGeneral = linhas.FindIndex(l => l.Trim() == "[General]");
            if (idxGeneral < 0) { linhas.Insert(0, "[General]"); idxGeneral = 0; }
            foreach (var par in pares)
            {
                int i = linhas.FindIndex(l => l.StartsWith(par.Item1 + "=", StringComparison.OrdinalIgnoreCase));
                var novo = par.Item1 + "=" + par.Item2;
                if (i >= 0) linhas[i] = novo;
                else linhas.Insert(idxGeneral + 1, novo);
            }
            File.WriteAllLines(caminho, linhas, new UTF8Encoding(false));
        }
    }
}
