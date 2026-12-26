using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using CobbleCrashers;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.7.2")]

static class Testes
{
    static int falhas;
    static string raiz;
    static void Ok(string nome, bool cond) { Console.WriteLine((cond ? "ok     " : "FALHOU ") + nome); if (!cond) falhas++; }
    static bool Recusa(Action a) { try { a(); return false; } catch (ErroPacote) { return true; } }
    static string Sha(string s) { using (var h = SHA512.Create()) return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-", ""); }

    static string Criar(string nome, string caminho, string conteudo, string url, Dictionary<string, string> extras)
    {
        var f = Path.Combine(raiz, nome);
        using (var z = ZipFile.Open(f, ZipArchiveMode.Create))
        {
            Action<string, string> por = (n, t) => { using (var w = new StreamWriter(z.CreateEntry(n).Open())) w.Write(t); };
            por("modrinth.index.json", "{\"versionId\":\"" + nome + "\",\"files\":[{\"path\":\"" + caminho + "\",\"hashes\":{\"sha512\":\"" + Sha(conteudo) + "\"},\"downloads\":[\"" + url + "\"],\"fileSize\":" + conteudo.Length + "}]}");
            foreach (var e in extras) por("overrides/" + e.Key, e.Value);
        }
        return f;
    }

    static int Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        raiz = Path.Combine(Path.GetTempPath(), "cc-launcher-testes-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(raiz);
        try { Rodar(); } finally { Directory.Delete(@"\\?\" + raiz, true); }
        Console.WriteLine(falhas == 0 ? "TODOS PASSARAM" : falhas + " FALHARAM");
        return falhas;
    }

    static void RodarInstalacao()
    {
        Func<Action, bool> erra = a => { try { a(); return false; } catch (ErroInstalacao) { return true; } };
        Func<string, string, byte[]> zip = (nome, texto) =>
        {
            var m = new MemoryStream();
            using (var z = new ZipArchive(m, ZipArchiveMode.Create, true))
                foreach (var n in new[] { nome, "CobbleCrashers\\prism\\prismlauncher.cfg" })
                    using (var w = new StreamWriter(z.CreateEntry(n).Open())) w.Write(texto);
            return m.ToArray();
        };
        const string leia = "CobbleCrashers\\LEIA-ME.txt";
        var outra = Path.Combine(raiz, "documentos"); Directory.CreateDirectory(outra);
        File.WriteAllText(Path.Combine(outra, "trabalho.txt"), "meu");
        var p = Instalacao.Destino(outra);
        Ok("pasta com arquivos usa subpasta", p == Path.Combine(outra, "CobbleCrashers"));
        Instalacao.Copiar(new MemoryStream(zip(leia, "v1")), p, x => { });
        Ok("instala o launcher", File.ReadAllText(Path.Combine(p, "LEIA-ME.txt")) == "v1");
        Ok("reconhece a instalação para atualizar", Instalacao.Destino(p) == p && Instalacao.Destino(outra) == p);

        File.WriteAllText(Path.Combine(p, "prism\\prismlauncher.cfg"), "ajustes");
        File.WriteAllText(Path.Combine(p, "prism\\accounts.json"), "conta");
        Instalacao.Copiar(new MemoryStream(zip(leia, "v2")), p, x => { });
        Ok("atualiza sem perder conta e ajustes", File.ReadAllText(Path.Combine(p, "LEIA-ME.txt")) == "v2"
            && File.ReadAllText(Path.Combine(p, "prism\\prismlauncher.cfg")) == "ajustes" && File.Exists(Path.Combine(p, "prism\\accounts.json")));
        var ic = Path.Combine(p, "prism\\instances\\cobblecrashers\\instance.cfg"); Directory.CreateDirectory(Path.GetDirectoryName(ic));
        File.WriteAllText(ic, "[General]\nJoinServerOnLaunch=true\nJoinServerOnLaunchAddress=cobblecrashers.bed.net.br\nname=x\n");
        Instalacao.Copiar(new MemoryStream(zip(leia, "v2")), p, x => { });
        Ok("atualizar tira a entrada automática", File.ReadAllText(ic).Replace("\r", "") == "[General]\nname=x\n");
        File.WriteAllText(ic, "JoinServerOnLaunch=true\nJoinServerOnLaunchAddress=outro\n");
        Instalacao.Copiar(new MemoryStream(zip(leia, "v2")), p, x => { });
        Ok("poupa outro servidor escolhido pelo jogador", File.ReadAllText(ic).Contains("JoinServerOnLaunch=true"));
        Ok("recusa arquivo fora da pasta", erra(() => Instalacao.Copiar(new MemoryStream(zip("CobbleCrashers\\..\\x.txt", "x")), p, x => { })));

        Ok("não apaga pasta que não é do launcher", erra(() => Instalacao.Apagar(outra)) && File.Exists(Path.Combine(outra, "trabalho.txt")));
        File.WriteAllText(Path.Combine(p, "foto.txt"), "do jogador");
        Instalacao.Apagar(p);
        Ok("desinstala e poupa arquivo alheio", !Directory.Exists(Path.Combine(p, "prism")) && File.Exists(Path.Combine(p, "foto.txt")));

        var at = Path.Combine(raiz, "atalhos"); Instalacao.CriarAtalho(at, p);
        Ok("cria atalho", File.Exists(Path.Combine(at, "Cobble Crashers.lnk")));
    }

    static string Soma(byte[] d, HashAlgorithm h) { using (h) return BitConverter.ToString(h.ComputeHash(d)).Replace("-", "").ToLowerInvariant(); }

    static void RodarJava()
    {
        Ok("aceita Java 21 de 64 bits", Java.RespostaBoa("os.arch=amd64\r\njava.version=21.0.4\r\njava.vendor=x"));
        Ok("recusa Java 17", !Java.RespostaBoa("os.arch=amd64\njava.version=17.0.4"));
        Ok("recusa Java 21 de 32 bits", !Java.RespostaBoa("os.arch=x86\njava.version=21.0.4"));

        const string cfgPadrao = "[General]\nname=x\nJavaPath=velho\n\n[UI]\na=b\n";
        Ok("grava o Java na seção certa", Java.Escolher(cfgPadrao, "C:\\Meu Java, 21\\bin\\javaw.exe")
            == "[General]\nOverrideJavaLocation=true\nJavaPath=\"C:/Meu Java, 21/bin/javaw.exe\"\nname=x\n\n[UI]\na=b\n");

        Func<string, string> nova = n =>
        {
            var d = Path.Combine(raiz, n); Directory.CreateDirectory(Path.Combine(d, "prism\\instances\\cobblecrashers"));
            File.WriteAllText(Path.Combine(d, "prism\\instances\\cobblecrashers\\instance.cfg"), "[General]\nname=x\n"); return d;
        };
        Func<string, string, string> criar = (n, v) =>
        {
            var d = Path.Combine(raiz, n); Directory.CreateDirectory(Path.Combine(d, "bin"));
            File.WriteAllText(Path.Combine(d, "release"), "IMPLEMENTOR=\"x\"\nJAVA_VERSION=\"" + v + "\"\n");
            var j = Path.Combine(d, "bin\\javaw.exe"); File.WriteAllText(j, "x"); return j;
        };
        Action<string, double> mudo = (t, p) => { };
        Func<string, byte[]> semRede = u => { throw new InvalidOperationException("não devia baixar"); };
        var j17 = criar("j17", "17.0.1"); var ruim = criar("j21ruim", "21"); var bom = criar("j21 bom", "21.0.4");

        var a = nova("java-a"); var testados = new List<string>();
        var achou = new Java(a, semRede, j => { testados.Add(j); return j == bom; }).Garantir(new[] { "C:\\nada\\bin\\javaw.exe", j17, ruim, bom }, mudo);
        Ok("usa o Java do computador", achou == bom && testados.Count == 2);
        Ok("na segunda vez mantém a escolha", new Java(a, semRede, j => false).Garantir(new string[0], mudo) == bom);

        // Lista e arquivos de mentira, no formato real
        Func<string, byte[]> b = t => Encoding.UTF8.GetBytes(t);
        var rede = new Dictionary<string, byte[]>();
        Action<string, string> montar = (caminho, site) =>
        {
            rede.Clear();
            rede["https://" + site + "/w"] = b("programa");
            var man = b("{\"files\":{\"bin\":{\"type\":\"directory\"},\"" + caminho + "\":{\"type\":\"file\",\"downloads\":{\"raw\":{\"url\":\"https://" + site + "/w\",\"size\":8,\"sha1\":\"" + Soma(b("programa"), SHA1.Create()) + "\"}}}}}");
            rede["https://piston-meta.mojang.com/m"] = man;
            var v21 = b("{\"runtimes\":[{\"runtimeOS\":\"windows-x64\",\"name\":\"java-runtime-delta\",\"downloadType\":\"manifest\",\"url\":\"https://piston-meta.mojang.com/m\",\"checksum\":{\"type\":\"sha1\",\"hash\":\"" + Soma(man, SHA1.Create()) + "\"}}]}");
            rede["https://meta.prismlauncher.org/v1/net.minecraft.java/java21.json"] = v21;
            rede["https://meta.prismlauncher.org/v1/net.minecraft.java/index.json"] = b("{\"versions\":[{\"version\":\"java21\",\"sha256\":\"" + Soma(v21, SHA256.Create()) + "\"}]}");
        };
        Func<string, bool> falhaLimpo = n =>
        {
            var d = nova(n);
            try { new Java(d, u => rede[u], j => true).Garantir(new string[0], mudo); return false; }
            catch (ErroJava) { var p = Path.Combine(d, "prism\\java"); return !Directory.Exists(p) || Directory.GetFileSystemEntries(p).Length == 0; }
        };
        const string mojang = "piston-data.mojang.com";
        montar("bin/javaw.exe", mojang);
        var c = nova("java-c");
        var baixado = new Java(c, u => rede[u], j => true).Garantir(new[] { j17 }, mudo);
        Ok("baixa quando falta", baixado == Path.Combine(c, "prism\\java\\java-runtime-delta\\bin\\javaw.exe") && File.ReadAllText(baixado) == "programa");
        Ok("não baixa de novo o Java", new Java(c, semRede, j => false).Garantir(new string[0], mudo) == baixado);
        rede["https://" + mojang + "/w"] = b("PROGRAMA");
        Ok("Java com defeito é recusado e não sobra nada", falhaLimpo("java-d"));
        montar("../../fora.exe", mojang); Ok("recusa Java fora da pasta", falhaLimpo("java-e"));
        montar("bin/javaw.exe", "exemplo.com"); Ok("recusa Java de outro site", falhaLimpo("java-f"));
    }

    static void Rodar()
    {
        RodarInstalacao();
        RodarJava();
        const string cdn = "https://cdn.modrinth.com/a.jar";
        foreach (var c in new[] { "../a.jar", "mods/../../a", "C:/a", "/mods/a", "mods\\..\\a", "", "prismlauncher.exe", "mods//a" })
            Ok("recusa caminho '" + c + "'", Recusa(() => Pacote.Validar(c)));
        Ok("aceita mods/a.jar", Pacote.Validar("mods/a.jar") == "mods/a.jar");

        var nada = new Dictionary<string, string>();
        Ok("recusa outro site", Recusa(() => new Pacote(Criar("site", "mods/a.jar", "x", "https://exemplo.com/a.jar", nada), null)));
        Ok("recusa http", Recusa(() => new Pacote(Criar("http", "mods/a.jar", "x", "http://cdn.modrinth.com/a.jar", nada), null)));

        var jogo = Path.Combine(raiz, "jogo");
        Func<string, string> ler = p => File.ReadAllText(Path.Combine(jogo, p));
        Func<string, bool> existe = p => File.Exists(Path.Combine(jogo, p));
        Action<string, double> mudo = (t, p) => { };
        int baixou = 0;
        Func<string, Func<string, Stream>> serve = t => u => { baixou++; return new MemoryStream(Encoding.UTF8.GetBytes(t)); };

        var v1 = Criar("v1", "mods/a.jar", "conteudo", cdn, new Dictionary<string, string> { { "mods/ccclient-1.jar", "um" }, { "options.txt", "padrao" } });
        Ok("arquivo trocado é recusado", Recusa(() => new Pacote(v1, serve("CONTEUDO")).Sincronizar(jogo, mudo)));
        Ok("arquivo trocado não fica na pasta", !existe("mods/a.jar") && !existe("mods/a.jar.baixando"));

        baixou = 0;
        new Pacote(v1, serve("conteudo")).Sincronizar(jogo, mudo);
        Ok("instala", ler("mods/a.jar") == "conteudo" && ler("mods/ccclient-1.jar") == "um" && ler("options.txt") == "padrao");
        new Pacote(v1, serve("conteudo")).Sincronizar(jogo, mudo);
        Ok("não baixa de novo", baixou == 1);

        File.WriteAllText(Path.Combine(jogo, "mods/a.jar"), "estragad");
        File.WriteAllText(Path.Combine(jogo, "mods/ccclient-1.jar"), "xx");
        new Pacote(v1, serve("conteudo")).Sincronizar(jogo, mudo);
        Ok("conserta arquivo estragado", ler("mods/a.jar") == "conteudo" && ler("mods/ccclient-1.jar") == "um");

        File.WriteAllText(Path.Combine(jogo, "options.txt"), "do jogador");
        File.WriteAllText(Path.Combine(jogo, "mods/meu.jar"), "meu");
        new Pacote(Criar("v2", "mods/a.jar", "conteudo", cdn, new Dictionary<string, string> { { "mods/ccclient-2.jar", "dois" }, { "options.txt", "padrao" } }), serve("conteudo")).Sincronizar(jogo, mudo);
        Ok("troca a versão do ccclient", !existe("mods/ccclient-1.jar") && ler("mods/ccclient-2.jar") == "dois");
        Ok("mantém opções e mods do jogador", ler("options.txt") == "do jogador" && existe("mods/meu.jar"));

        // Versão light
        var lista = Path.Combine(raiz, "light.txt"); File.WriteAllText(lista, "# comentário\r\n\r\n  VISUAL \r\n", new UTF8Encoding(true));
        var light = Pacote.LerLight(lista);
        Ok("lê a lista light", light.Length == 1 && light[0] == "VISUAL");
        Ok("light só vale para mods e texturas", Pacote.ForaDaLight("resourcepacks/meu visual/a/b.png", light) && !Pacote.ForaDaLight("config/visual.toml", light) && !Pacote.ForaDaLight("mods/outro.jar", light));
        var jl = Path.Combine(raiz, "jogo-light"); Func<string, bool> tem = p => File.Exists(Path.Combine(jl, p)); var op = Path.Combine(jl, "options.txt");
        var pl = Criar("light", "mods/visual-1.jar", "conteudo", cdn, new Dictionary<string, string> { { "mods/base.jar", "b" }, { "mods/visual-extra.jar", "e" }, { "options.txt", "fov:1\nresourcePacks:[\"mod/visual\"]\n" } });
        baixou = 0;
        new Pacote(pl, serve("conteudo")).Sincronizar(jl, mudo, light);
        Ok("light não baixa nem instala os visuais", baixou == 0 && !tem("mods/visual-1.jar") && !tem("mods/visual-extra.jar") && tem("mods/base.jar"));
        File.WriteAllText(op, "fov:2\nresourcePacks:[]\n"); File.WriteAllText(Path.Combine(jl, "mods/visual-do-jogador.jar"), "meu");
        new Pacote(pl, serve("conteudo")).Sincronizar(jl, mudo, light);
        new Pacote(pl, serve("conteudo")).Sincronizar(jl, mudo);
        Ok("volta para a completa com as texturas", tem("mods/visual-1.jar") && tem("mods/visual-extra.jar") && File.ReadAllText(op).Replace("\r", "") == "fov:2\nresourcePacks:[\"mod/visual\"]\n");
        File.WriteAllText(op, "resourcePacks:[\"novo\"]\n");
        new Pacote(pl, serve("conteudo")).Sincronizar(jl, mudo);
        Ok("na completa não mexe nas texturas", File.ReadAllText(op) == "resourcePacks:[\"novo\"]\n");
        new Pacote(pl, serve("conteudo")).Sincronizar(jl, mudo, light);
        Ok("light tira os visuais e poupa mod do jogador", !tem("mods/visual-1.jar") && !tem("mods/visual-extra.jar") && tem("mods/visual-do-jogador.jar"));

        var fundo = "resourcepacks/" + new string('a', 120) + "/" + new string('b', 120) + "/c.json";
        new Pacote(Criar("longo", "mods/a.jar", "conteudo", cdn, new Dictionary<string, string> { { fundo, "x" } }), serve("conteudo")).Sincronizar(jogo, mudo);
        Ok("aceita caminho com mais de 260 letras", File.Exists(@"\\?\" + Path.Combine(jogo, fundo.Replace('/', '\\'))));
    }
}
