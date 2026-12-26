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
        Ok("recusa arquivo fora da pasta", erra(() => Instalacao.Copiar(new MemoryStream(zip("CobbleCrashers\\..\\x.txt", "x")), p, x => { })));

        Ok("não apaga pasta que não é do launcher", erra(() => Instalacao.Apagar(outra)) && File.Exists(Path.Combine(outra, "trabalho.txt")));
        File.WriteAllText(Path.Combine(p, "foto.txt"), "do jogador");
        Instalacao.Apagar(p);
        Ok("desinstala e poupa arquivo alheio", !Directory.Exists(Path.Combine(p, "prism")) && File.Exists(Path.Combine(p, "foto.txt")));

        var at = Path.Combine(raiz, "atalhos"); Instalacao.CriarAtalho(at, p);
        Ok("cria atalho", File.Exists(Path.Combine(at, "Cobble Crashers.lnk")));
    }

    static void Rodar()
    {
        RodarInstalacao();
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

        var fundo = "resourcepacks/" + new string('a', 120) + "/" + new string('b', 120) + "/c.json";
        new Pacote(Criar("longo", "mods/a.jar", "conteudo", cdn, new Dictionary<string, string> { { fundo, "x" } }), serve("conteudo")).Sincronizar(jogo, mudo);
        Ok("aceita caminho com mais de 260 letras", File.Exists(@"\\?\" + Path.Combine(jogo, fundo.Replace('/', '\\'))));
    }
}
