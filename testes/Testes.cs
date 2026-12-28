using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using AstralLauncher;

[assembly: TargetFramework(".NETFramework,Version=v4.7.2")]

static class Testes
{
    static int Main()
    {
        var tmp = Path.Combine(Path.GetTempPath(), "CobbleCrashersFreesm-testes-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmp);
        try
        {
            TestarUuidOffline();
            TestarContasOffline(tmp);
            TestarPacoteMrpack(tmp);
            TestarPacoteInstanciaZip(tmp);
            TestarInstalacaoPreservaJogador(tmp);
            TestarJavaConfig();
            Console.WriteLine("TODOS OS TESTES PASSARAM.");
            return 0;
        }
        finally
        {
            try { Directory.Delete(tmp, true); } catch { }
        }
    }

    static void Assert(bool cond, string msg)
    {
        if (!cond) throw new Exception("FALHA: " + msg);
    }

    static void TestarUuidOffline()
    {
        var uuid = Contas.UuidOffline("Steve");
        Assert(uuid.Length == 32, "UUID deve ter 32 hex");
        Assert(uuid[12] == '3', "UUID deve ser versão 3");
        Assert("89ab".IndexOf(uuid[16]) >= 0, "UUID deve ter variante IETF");
        Assert(Contas.ValidarNick("  Astro_01 ") == "Astro_01", "ValidarNick deve aparar espaços");
        bool erro = false;
        try { Contas.ValidarNick("a!"); } catch (ErroConta) { erro = true; }
        Assert(erro, "Nick inválido deve lançar ErroConta");
    }

    static void TestarContasOffline(string tmp)
    {
        var accPath = Path.Combine(tmp, "accounts.json");
        Contas.GarantirOffline(accPath, "Astronauta");
        Assert(File.Exists(accPath), "accounts.json deve ser criado");

        var ser = new JavaScriptSerializer();
        var raiz = (Dictionary<string, object>)ser.DeserializeObject(File.ReadAllText(accPath, Encoding.UTF8));
        Assert(Convert.ToInt32(raiz["formatVersion"]) == 3, "formatVersion deve ser 3");
        var lista = (object[])raiz["accounts"];
        Assert(lista.Length == 1, "Deve haver 1 conta offline");
        var primeira = (Dictionary<string, object>)lista[0];
        Assert((string)primeira["type"] == "Offline", "Tipo deve ser Offline");
        Assert(Convert.ToBoolean(primeira["active"]), "Primeira conta deve ficar ativa");

        Contas.GarantirOffline(accPath, "Cosmo");
        raiz = (Dictionary<string, object>)ser.DeserializeObject(File.ReadAllText(accPath, Encoding.UTF8));
        lista = (object[])raiz["accounts"];
        Assert(lista.Length == 2, "Deve preservar contas anteriores");

        Contas.GarantirOffline(accPath, "Astronauta");
        raiz = (Dictionary<string, object>)ser.DeserializeObject(File.ReadAllText(accPath, Encoding.UTF8));
        lista = (object[])raiz["accounts"];
        Assert(lista.Length == 2, "Não deve duplicar conta existente");
    }

    static void TestarPacoteMrpack(string tmp)
    {
        var modBytes = Encoding.UTF8.GetBytes("jar-de-teste");
        string sha512;
        using (var h = SHA512.Create())
            sha512 = BitConverter.ToString(h.ComputeHash(modBytes)).Replace("-", "").ToLowerInvariant();

        var mrpack = Path.Combine(tmp, "modpack.mrpack");
        using (var z = ZipFile.Open(mrpack, ZipArchiveMode.Create))
        {
            var idx = z.CreateEntry("modrinth.index.json");
            using (var w = new StreamWriter(idx.Open(), new UTF8Encoding(false)))
                w.Write("{\"versionId\":\"1.0\",\"files\":[{\"path\":\"mods/ccclient.jar\",\"hashes\":{\"sha512\":\"" + sha512 + "\"},\"downloads\":[\"https://cdn.modrinth.com/data/abc/ccclient.jar\"],\"fileSize\":" + modBytes.Length + "}]}");
            var ov = z.CreateEntry("overrides/config/cobble.toml");
            using (var w = new StreamWriter(ov.Open(), new UTF8Encoding(false))) w.Write("ok = true");
            var opt = z.CreateEntry("overrides/options.txt");
            using (var w = new StreamWriter(opt.Open(), new UTF8Encoding(false))) w.Write("fov:70");
        }

        var jogo = Path.Combine(tmp, "jogo-mrpack");
        int downloads = 0;
        var p = new Pacote(mrpack, url => { downloads++; return new MemoryStream(modBytes); });
        p.Sincronizar(jogo, (t, prog) => { });

        Assert(downloads == 1, "Deve baixar o mod 1 vez");
        Assert(File.Exists(Path.Combine(jogo, @"mods\ccclient.jar")), "Mod deve existir");
        Assert(File.Exists(Path.Combine(jogo, @"config\cobble.toml")), "Config override deve existir");

        File.WriteAllText(Path.Combine(jogo, "options.txt"), "fov:90");
        p.Sincronizar(jogo, (t, prog) => { });
        Assert(downloads == 1, "Não deve baixar novamente arquivo válido");
        Assert(File.ReadAllText(Path.Combine(jogo, "options.txt")) == "fov:90", "options.txt do jogador deve ser preservado");
    }

    static void TestarPacoteInstanciaZip(string tmp)
    {
        var zip = Path.Combine(tmp, "Cobble Crashers.zip");
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            Escrever(z, "minecraft/mods/ccclient-0.94.0.jar", "cc");
            Escrever(z, "minecraft/cobblemon/riding_perspectives.json", "{}");
            Escrever(z, "minecraft/resourcepacks/cobblecrashers/pack.mcmeta", "{}");
            Escrever(z, "minecraft/servers.dat", "srv");
            Escrever(z, "minecraft/saves/MundoPessoal/level.dat", "nao-copiar");
            Escrever(z, "minecraft/screenshots/foto.png", "nao-copiar");
            Escrever(z, "minecraft/.mixin.out/x.class", "nao-copiar");
        }

        var jogo = Path.Combine(tmp, "jogo-zip");
        var p = new Pacote(zip, url => { throw new Exception("Não deveria baixar da web"); });
        p.Sincronizar(jogo, (t, prog) => { });

        Assert(File.Exists(Path.Combine(jogo, @"mods\ccclient-0.94.0.jar")), "Mod do zip deve ser extraído");
        Assert(File.Exists(Path.Combine(jogo, @"cobblemon\riding_perspectives.json")), "Pasta cobblemon deve ser extraída");
        Assert(File.Exists(Path.Combine(jogo, @"resourcepacks\cobblecrashers\pack.mcmeta")), "Resourcepack deve ser extraído");
        Assert(File.Exists(Path.Combine(jogo, "servers.dat")), "servers.dat deve ser extraído na primeira vez");
        Assert(!Directory.Exists(Path.Combine(jogo, "saves")), "saves/ pessoal não deve ser extraído");
        Assert(!Directory.Exists(Path.Combine(jogo, "screenshots")), "screenshots/ pessoal não deve ser extraído");
        Assert(!Directory.Exists(Path.Combine(jogo, ".mixin.out")), ".mixin.out/ não deve ser extraído");

        // Preserva servers.dat do jogador em sincronização posterior
        File.WriteAllText(Path.Combine(jogo, "servers.dat"), "custom");
        p.Sincronizar(jogo, (t, prog) => { });
        Assert(File.ReadAllText(Path.Combine(jogo, "servers.dat")) == "custom", "servers.dat do jogador deve ser preservado");
    }

    static void Escrever(ZipArchive z, string caminho, string conteudo)
    {
        var e = z.CreateEntry(caminho);
        using (var w = new StreamWriter(e.Open(), new UTF8Encoding(false))) w.Write(conteudo);
    }

    static void TestarInstalacaoPreservaJogador(string tmp)
    {
        var zipPath = Path.Combine(tmp, "launcher.zip");
        using (var z = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            Escrever(z, "CobbleCrashers/freesm/freesmlauncher.cfg", "ApplicationTheme=cobblecrashers");
            Escrever(z, "CobbleCrashers/freesm/instances/cobblecrashers/minecraft/servers.dat", "padrao");
            Escrever(z, "CobbleCrashers/arquivos/logo.png", "v2");
        }

        var destino = Path.Combine(tmp, "inst");
        Directory.CreateDirectory(Path.Combine(destino, @"freesm\instances\cobblecrashers\minecraft"));
        File.WriteAllText(Path.Combine(destino, @"freesm\freesmlauncher.cfg"), "ApplicationTheme=custom_user");
        File.WriteAllText(Path.Combine(destino, @"freesm\instances\cobblecrashers\minecraft\servers.dat"), "meu-servidor");

        using (var s = File.OpenRead(zipPath)) Instalacao.Copiar(s, destino, p => { });

        Assert(Instalacao.EhNossa(destino), "Marca de instalação deve existir");
        Assert(File.ReadAllText(Path.Combine(destino, @"freesm\freesmlauncher.cfg")) == "ApplicationTheme=custom_user", "Config do jogador não deve ser sobrescrita");
        Assert(File.ReadAllText(Path.Combine(destino, @"freesm\instances\cobblecrashers\minecraft\servers.dat")) == "meu-servidor", "servers.dat do jogador não deve ser sobrescrito");
        Assert(File.ReadAllText(Path.Combine(destino, @"arquivos\logo.png")) == "v2", "Assets devem ser atualizados");
    }

    static void TestarJavaConfig()
    {
        Assert(Java.RespostaBoa("os.arch=amd64\njava.version=21.0.5\n"), "Java 21 x64 deve ser aceito");
        Assert(!Java.RespostaBoa("os.arch=amd64\njava.version=17.0.9\n"), "Java 17 deve ser recusado");
        var cfg = Java.Escolher("[General]\nname=Cobble Crashers\n", @"C:\Java21\bin\javaw.exe");
        Assert(cfg.Contains("OverrideJavaLocation=true") && cfg.Contains("C:/Java21/bin/javaw.exe"), "JavaPath deve ser gravado com barras /");
    }
}
