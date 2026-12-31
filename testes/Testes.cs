using System;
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
            TestarPacoteMrpackELight(tmp);
            TestarPacoteInstanciaZip(tmp);
            TestarInstalacaoPreservaJogador(tmp);
            TestarJavaConfig();
            TestarMemoriaRam(tmp);
            TestarAtualizadorGitHub(tmp);
            TestarTituloJanela();
            TestarContaOficial(tmp);
            TestarMidia(tmp);
            TestarLogsMclogs(tmp);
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

    static string Sha512(byte[] data)
    {
        using (var h = SHA512.Create())
            return BitConverter.ToString(h.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
    }

    static void TestarPacoteMrpackELight(string tmp)
    {
        var cobbleBytes = Encoding.UTF8.GetBytes("cobblemon-jar");
        var punchyBytes = Encoding.UTF8.GetBytes("punchy-jar");
        var punchyMovesBytes = Encoding.UTF8.GetBytes("punchy-moves-jar");

        var mrpack = Path.Combine(tmp, "modpack.mrpack");
        using (var z = ZipFile.Open(mrpack, ZipArchiveMode.Create))
        {
            Escrever(z, "modrinth.index.json",
                "{\"versionId\":\"1.0\",\"files\":["
                + "{\"path\":\"mods/Cobblemon-1.8.4.jar\",\"hashes\":{\"sha512\":\"" + Sha512(cobbleBytes) + "\"},\"downloads\":[\"https://cdn.modrinth.com/data/a/cobble.jar\"],\"fileSize\":" + cobbleBytes.Length + "},"
                + "{\"path\":\"mods/punchy-3.2c.jar\",\"hashes\":{\"sha512\":\"" + Sha512(punchyBytes) + "\"},\"downloads\":[\"https://cdn.modrinth.com/data/b/punchy.jar\"],\"fileSize\":" + punchyBytes.Length + "},"
                + "{\"path\":\"mods/punchy-moves-1.1.jar\",\"hashes\":{\"sha512\":\"" + Sha512(punchyMovesBytes) + "\"},\"downloads\":[\"https://cdn.modrinth.com/data/c/punchy-moves.jar\"],\"fileSize\":" + punchyMovesBytes.Length + "}"
                + "]}");
            Escrever(z, "overrides/mods/ccclient-0.141.1.jar", "cc");
            Escrever(z, "overrides/config/cobble.toml", "ok = true");
            Escrever(z, "overrides/options.txt", "fov:70");
            Escrever(z, "overrides/saves/MundoPessoal/level.dat", "ignorar");
            Escrever(z, "overrides/.mixin.out/a.class", "ignorar");
        }

        var jogo = Path.Combine(tmp, "jogo-mrpack");
        int downloads = 0;
        var p = new Pacote(mrpack, url =>
        {
            downloads++;
            if (url.Contains("cobble")) return new MemoryStream(cobbleBytes);
            if (url.Contains("punchy-moves")) return new MemoryStream(punchyMovesBytes);
            return new MemoryStream(punchyBytes);
        });

        // 1. Versão completa: instala tudo, ignora saves e .mixin.out
        p.Sincronizar(jogo, (t, prog) => { }, null);
        Assert(downloads == 3, "Versão completa deve baixar os 3 mods");
        Assert(File.Exists(Path.Combine(jogo, @"mods\Cobblemon-1.8.4.jar")), "Cobblemon deve existir");
        Assert(File.Exists(Path.Combine(jogo, @"mods\punchy-3.2c.jar")), "Punchy deve existir na completa");
        Assert(File.Exists(Path.Combine(jogo, @"mods\punchy-moves-1.1.jar")), "Punchy Moves deve existir na completa");
        Assert(File.Exists(Path.Combine(jogo, @"mods\ccclient-0.141.1.jar")), "ccclient override deve existir");
        Assert(!Directory.Exists(Path.Combine(jogo, "saves")), "saves/ pessoal deve ser ignorado");
        Assert(!Directory.Exists(Path.Combine(jogo, ".mixin.out")), ".mixin.out/ deve ser ignorado");

        // 2. Versão Light (desativa punchy): remove punchy e punchy-moves, mantém Cobblemon e ccclient
        File.WriteAllText(Path.Combine(jogo, "options.txt"), "fov:90");
        p.Sincronizar(jogo, (t, prog) => { }, new[] { "punchy" });
        Assert(downloads == 3, "Trocar para light não baixa nada");
        Assert(File.Exists(Path.Combine(jogo, @"mods\Cobblemon-1.8.4.jar")), "Cobblemon continua na Light");
        Assert(File.Exists(Path.Combine(jogo, @"mods\ccclient-0.141.1.jar")), "ccclient continua na Light");
        Assert(!File.Exists(Path.Combine(jogo, @"mods\punchy-3.2c.jar")), "punchy deve ser removido na Light");
        Assert(!File.Exists(Path.Combine(jogo, @"mods\punchy-moves-1.1.jar")), "punchy-moves deve ser removido na Light");
        Assert(File.ReadAllText(Path.Combine(jogo, "options.txt")) == "fov:90", "options.txt do jogador deve ser preservado");

        // 3. Voltar para versão completa: baixa apenas os dois mods do punchy novamente
        p.Sincronizar(jogo, (t, prog) => { }, null);
        Assert(downloads == 5, "Voltar para completa deve baixar só os 2 mods do punchy");
        Assert(File.Exists(Path.Combine(jogo, @"mods\punchy-3.2c.jar")), "punchy deve voltar na completa");
        Assert(File.Exists(Path.Combine(jogo, @"mods\punchy-moves-1.1.jar")), "punchy-moves deve voltar na completa");
    }

    static void TestarPacoteInstanciaZip(string tmp)
    {
        var zip = Path.Combine(tmp, "Cobble Crashers.zip");
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            Escrever(z, "minecraft/mods/ccclient-0.141.1.jar", "cc");
            Escrever(z, "minecraft/mods/punchy-3.2c.jar", "p");
            Escrever(z, "minecraft/cobblemon/riding_perspectives.json", "{}");
            Escrever(z, "minecraft/resourcepacks/cobblecrashers/pack.mcmeta", "{}");
            Escrever(z, "minecraft/servers.dat", "srv");
            Escrever(z, "minecraft/saves/MundoPessoal/level.dat", "nao-copiar");
        }

        var jogo = Path.Combine(tmp, "jogo-zip");
        var p = new Pacote(zip, url => { throw new Exception("Não deveria baixar da web"); });
        p.Sincronizar(jogo, (t, prog) => { }, new[] { "punchy" });

        Assert(File.Exists(Path.Combine(jogo, @"mods\ccclient-0.141.1.jar")), "Mod do zip deve ser extraído");
        Assert(!File.Exists(Path.Combine(jogo, @"mods\punchy-3.2c.jar")), "punchy deve ficar de fora na Light");
        Assert(File.Exists(Path.Combine(jogo, "servers.dat")), "servers.dat deve ser extraído na primeira vez");
        Assert(!Directory.Exists(Path.Combine(jogo, "saves")), "saves/ pessoal não deve ser extraído");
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

    static void TestarMemoriaRam(string tmp)
    {
        Assert(Memoria.MaximoSeguroGb(8) == 6, "PC de 8 GB deve limitar em 6 GB");
        Assert(Memoria.MaximoSeguroGb(32) == 16, "PC de 32 GB deve respeitar teto de 16 GB");

        var cfg = Path.Combine(tmp, "freesmlauncher.cfg");
        var inst = Path.Combine(tmp, "instance.cfg");
        File.WriteAllText(cfg, "[General]\nMinMemAlloc=1024\nMaxMemAlloc=6144\n");
        File.WriteAllText(inst, "[General]\nOverrideMemory=true\n");

        Assert(Memoria.LerGb(cfg, 14) == 6, "Deve ler 6 GB de 6144 MB");
        Memoria.SalvarGb(cfg, inst, 8, 14);
        Assert(Memoria.LerGb(cfg, 14) == 8, "Deve salvar e reler 8 GB");
        Assert(File.ReadAllText(cfg).Contains("MaxMemAlloc=8192"), "MaxMemAlloc deve ser 8192 MB");
        Assert(File.ReadAllText(inst).Contains("OverrideMemory=false"), "Instância deve usar a RAM configurada no launcher");
    }

    static void TestarAtualizadorGitHub(string tmp)
    {
        var packV1 = Encoding.UTF8.GetBytes("mrpack-v1");
        var packV2 = Encoding.UTF8.GetBytes("mrpack-v2-atualizado");
        string sha1, sha2;
        using (var h = SHA256.Create())
        {
            sha1 = BitConverter.ToString(h.ComputeHash(packV1)).Replace("-", "").ToLowerInvariant();
            sha2 = BitConverter.ToString(h.ComputeHash(packV2)).Replace("-", "").ToLowerInvariant();
        }

        string versaoAtual = "1.0.0", shaAtual = sha1;
        byte[] bytesAtual = packV1;

        var atu = new Atualizador(
            "https://raw.githubusercontent.com/ViniciusAle/CC-Launcher/main/modpack/versao.json",
            "https://raw.githubusercontent.com/ViniciusAle/CC-Launcher/main/modpack/",
            url =>
            {
                if (url.Contains("versao.json"))
                {
                    var j = "{\"versao\":\"" + versaoAtual + "\",\"arquivo\":\"CobbleCrashers.mrpack\",\"sha256\":\"" + shaAtual + "\",\"tamanho\":" + bytesAtual.Length + "}";
                    return new MemoryStream(Encoding.UTF8.GetBytes(j));
                }
                return new MemoryStream(bytesAtual);
            });

        var pastaArq = Path.Combine(tmp, "arquivos-upd");
        Directory.CreateDirectory(pastaArq);

        // Sem pacote local: deve detectar atualização disponível e baixar v1
        var r1 = atu.Verificar(pastaArq);
        Assert(r1.TemAtualizacao && r1.Remoto.Versao == "1.0.0", "Deve pedir download inicial do modpack");
        atu.BaixarAtualizacao(r1.Remoto, pastaArq, (t, p) => { });
        Assert(File.Exists(Path.Combine(pastaArq, "pacote.mrpack")), "pacote.mrpack deve ser salvo");

        // Conferência logo após baixar: já está atualizado
        var r2 = atu.Verificar(pastaArq);
        Assert(!r2.TemAtualizacao, "Não deve acusar atualização quando SHA-256 bate");

        // Simula nova versão publicada no Git (v1.1.0)
        versaoAtual = "1.1.0"; shaAtual = sha2; bytesAtual = packV2;
        var r3 = atu.Verificar(pastaArq);
        Assert(r3.TemAtualizacao && r3.Remoto.Versao == "1.1.0", "Deve detectar nova versão no Git");
        atu.BaixarAtualizacao(r3.Remoto, pastaArq, (t, p) => { });
        Assert(Atualizador.CalcularSha256(Path.Combine(pastaArq, "pacote.mrpack")) == sha2, "Modpack deve atualizar para v1.1.0");
    }

    static void TestarTituloJanela()
    {
        Assert(Config.NormalizarTituloJanela("Settings - Freesm Launcher Spruce 3.1.0") == "Configurações - CobbleCrashers", "Deve traduzir Settings e Freesm Launcher");
        Assert(Config.NormalizarTituloJanela("Freesm Launcher - Freesm Launcher Spruce 3.1.0") == "CobbleCrashers", "Deve evitar nome duplicado");
        Assert(Config.NormalizarTituloJanela("Freesm Launcher") == "CobbleCrashers", "Deve trocar título principal");
        Assert(Config.NormalizarTituloJanela("Adicionar conta Microsoft - Freesm Launcher Spruce 3.1.0") == "Adicionar conta Microsoft - CobbleCrashers", "Deve preservar título do diálogo");
    }

    static void TestarContaOficial(string tmp)
    {
        var acc = Path.Combine(tmp, "accounts-oficial.json");
        Contas.GarantirOffline(acc, "OfflinePlayer1");
        Assert(Contas.ObterOficial(acc) == null, "Só conta offline não deve ser considerada oficial");

        File.WriteAllText(acc, "{\"formatVersion\":3,\"accounts\":[{\"active\":true,\"type\":\"Offline\",\"profile\":{\"name\":\"OfflinePlayer1\"}},{\"type\":\"MSA\",\"profile\":{\"name\":\"SteveOficial\"}}]}");
        var of = Contas.ObterOficial(acc);
        Assert(of != null && of.Nick == "SteveOficial" && of.Tipo == "MSA", "Deve detectar conta oficial Microsoft mesmo se offline estava ativa antes");
    }

    static void TestarMidia(string tmp)
    {
        var xml = "<?xml version=\"1.0\" encoding=\"UTF-8\"?><feed xmlns:yt=\"http://www.youtube.com/xml/schemas/2015\" xmlns=\"http://www.w3.org/2005/Atom\"><entry><yt:videoId>pGp3GMHTnVg</yt:videoId><title>Esse morango TRIPLICOU</title><link rel=\"alternate\" href=\"https://www.youtube.com/watch?v=pGp3GMHTnVg\"/></entry></feed>";
        var v = Midia.AnalisarRssYoutube(xml);
        Assert(v != null && v.VideoId == "pGp3GMHTnVg" && v.Titulo == "Esse morango TRIPLICOU", "Deve extrair último vídeo do RSS do YouTube");

        var pasta = Path.Combine(tmp, "midia");
        var jpgFake = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 16, 74, 70, 73, 70, 0, 1, 1, 0 };
        var mp4Fake = new byte[] { 0x00, 0x00, 0x00, 0x18, (byte)'f', (byte)'t', (byte)'y', (byte)'p', (byte)'m', (byte)'p', (byte)'4', (byte)'2', 0, 0, 0, 0 };
        var salvo = Midia.AtualizarBanner(pasta, url => jpgFake);
        Assert(salvo != null && File.Exists(salvo), "Deve salvar banner válido em cache");
        Assert(Midia.AtualizarBanner(pasta, url => Encoding.UTF8.GetBytes("nao-e-imagem")) == null, "Deve rejeitar resposta que não é imagem");
        Assert(Midia.EhVideoValido(mp4Fake), "Deve aceitar cabeçalho MP4 válido");
        Assert(!Midia.EhVideoValido(jpgFake), "Não deve confundir JPG com vídeo");

        // Simula banner.mp4 presente no GitHub -> baixa para slot A e não rebaixa com mesmo ETag
        int downloadsVid = 0;
        var resVid1 = Midia.AtualizarBannerMidia(
            pasta,
            u => new InfoArquivoRemoto { Existe = true, Assinatura = "v1", Tamanho = mp4Fake.Length },
            u => { if (u.Contains("banner.mp4")) { downloadsVid++; return mp4Fake; } return jpgFake; });
        Assert(resVid1.TemVideo && downloadsVid == 1, "Deve baixar banner.mp4 quando disponível no GitHub");

        var resVid2 = Midia.AtualizarBannerMidia(
            pasta,
            u => new InfoArquivoRemoto { Existe = true, Assinatura = "v1", Tamanho = mp4Fake.Length },
            u => { if (u.Contains("banner.mp4")) { downloadsVid++; return mp4Fake; } return jpgFake; });
        Assert(resVid2.TemVideo && downloadsVid == 1, "Não deve baixar novamente o mesmo banner.mp4 se ETag não mudou");

        // Novo ETag -> troca para slot B sem travar o arquivo anterior
        var resVid3 = Midia.AtualizarBannerMidia(
            pasta,
            u => new InfoArquivoRemoto { Existe = true, Assinatura = "v2", Tamanho = mp4Fake.Length },
            u => { if (u.Contains("banner.mp4")) { downloadsVid++; return mp4Fake; } return jpgFake; });
        Assert(resVid3.TemVideo && downloadsVid == 2 && resVid3.CaminhoVideo != resVid1.CaminhoVideo, "Deve alternar slot A/B ao atualizar vídeo");

        // Vídeo removido do GitHub (404) -> volta automaticamente para imagem
        var resImg = Midia.AtualizarBannerMidia(
            pasta,
            u => new InfoArquivoRemoto { Existe = !u.Contains("banner.mp4"), Assinatura = "v1", Tamanho = jpgFake.Length },
            u => jpgFake);
        Assert(!resImg.TemVideo && File.Exists(resImg.CaminhoImagem), "Deve voltar para banner.jpg quando banner.mp4 não existir no GitHub");
    }

    static void TestarLogsMclogs(string tmp)
    {
        var jogo = Path.Combine(tmp, "jogo-log");
        var freesm = Path.Combine(tmp, "freesm-log");
        Directory.CreateDirectory(Path.Combine(jogo, "logs"));
        Directory.CreateDirectory(freesm);
        var latest = Path.Combine(jogo, "logs", "latest.log");

        // Mantém o arquivo aberto para escrita (como o Minecraft faz) e valida leitura compartilhada
        using (var lockStream = new FileStream(latest, FileMode.Create, FileAccess.Write, FileShare.ReadWrite))
        {
            var bytes = Encoding.UTF8.GetBytes(
                "[12:00:00] [main/INFO]: Cobble Crashers iniciado\n" +
                "[12:00:01] [main/INFO]: Loading C:/Games/libraries/mod.jar\n" +
                "[12:00:02] [Render thread/INFO]: [System] [CHAT] Bem-vindo! Use /login <senha> para entrar.\n" +
                "[12:00:03] [Render thread/INFO]: [System] [CHAT] MinhaSenhaDireta99\n" +
                "[12:00:04] [main/INFO]: Player executed /login SuperSecreta123\n" +
                "[12:00:05] [main/INFO]: Player executed /l OutraSenha456\n" +
                "[12:00:06] [main/INFO]: Player executed /register NovaSenha789 NovaSenha789\n" +
                "[12:00:07] [main/INFO]: Player executed /email jogador@exemplo.com\n" +
                "[12:00:08] [main/INFO]: --accessToken eyJhbGciOiJSUzI1NiJ9.segredo\n" +
                "[12:00:09] [main/ERROR]: java.lang.NullPointerException: erro real de mod\n");
            lockStream.Write(bytes, 0, bytes.Length);
            lockStream.Flush();

            var texto = Logs.ColetarLog(jogo, freesm, DateTime.UtcNow.AddMinutes(-1));
            Assert(texto.Contains("Cobble Crashers iniciado"), "Deve manter linhas normais da log");
            Assert(texto.Contains("C:/Games/libraries/mod.jar"), "Não deve corromper caminhos de arquivos");
            Assert(texto.Contains("NullPointerException: erro real de mod"), "Deve preservar erros de mods para suporte");
            Assert(!texto.Contains("SuperSecreta123"), "Deve remover senha de /login");
            Assert(!texto.Contains("OutraSenha456"), "Deve remover senha de /l");
            Assert(!texto.Contains("NovaSenha789"), "Deve remover senha de /register");
            Assert(!texto.Contains("MinhaSenhaDireta99"), "Deve remover senha digitada no chat logo após prompt de auth");
            Assert(!texto.Contains("jogador@exemplo.com"), "Deve remover e-mail");
            Assert(!texto.Contains("eyJhbGciOiJSUzI1NiJ9"), "Deve remover accessToken");

            string enviado = null;
            var url = Logs.EnviarMclogs(texto, (u, body) =>
            {
                enviado = body;
                return "{\"success\":true,\"id\":\"AbC1234\",\"url\":\"https://mclo.gs/AbC1234\"}";
            });
            Assert(url == "https://mclo.gs/AbC1234", "Deve extrair URL retornada pelo mclo.gs");
            Assert(enviado != null && enviado.Contains("CobbleCrashersLauncher"), "Deve enviar source e content em JSON");
        }
    }
}
