// Tests on the Mac: the engine against the JVM, then whole apps. "-- file.apk" opens any APK. © Eliel 2026
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Droid;

static class Program
{
    static int passed, failed;

    static void Check(bool ok, string what, object got = null)
    {
        if (ok) { passed++; return; }
        failed++;
        Console.WriteLine("FALHOU: " + what + (got == null ? "" : "  [veio: " + got + "]"));
    }

    static void Eq(object want, object got, string what) { Check(Equals(want, got), what + " = " + want, got); }

    static string Root()
    {
        var d = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (d != null && !File.Exists(Path.Combine(d.FullName, "demo", "demo.apk"))) d = d.Parent;
        if (d == null) throw new FileNotFoundException("rode de dentro do projeto");
        return d.FullName;
    }

    static int Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        if (args.Length > 0 && args[0] == "bench") return Bench(Root());
        if (args.Length > 0) return Open(args[0]);
        string root = Root();
        foreach (var test in new Action<string>[] { Engine, Demo, Lab })
        {
            try { test(root); }
            catch (Exception e) { failed++; Console.WriteLine("FALHOU " + test.Method.Name + ": " + e); }
        }
        Console.WriteLine(passed + " passaram, " + failed + " falharam");
        return failed == 0 ? 0 : 1;
    }

    static Vm EngineVm(string root) { return new Vm(new[] { new Dex(File.ReadAllBytes(Path.Combine(root, "demo/engine/engine.dex"))) }); }

    static string Static(Vm vm, string name)
    {
        var c = vm.Class("Engine");
        vm.Init(c);
        vm.Run(vm.Find(c, name + "()java/lang/String"), null);
        return (string)vm.RO;
    }

    static void Engine(string root)
    {
        int before = passed;
        var vm = EngineVm(root);
        foreach (string line in File.ReadAllLines(Path.Combine(root, "demo/engine/expected.txt")))
        {
            var p = line.Split('\t');
            string want = Encoding.UTF8.GetString(Convert.FromBase64String(p[1])), got;
            try { got = Static(vm, p[0]); }
            catch (Exception e) { got = "exceção: " + e.Message; }
            if (got != want)
            {
                int at = 0;
                while (at < Math.Min(got.Length, want.Length) && got[at] == want[at]) at++;
                int from = Math.Max(0, at - 30);
                Check(false, p[0] + " na posição " + at + " esperado …" + want.Substring(from, Math.Min(90, want.Length - from)), "…" + got.Substring(from, Math.Min(90, got.Length - from)));
            }
            else passed++;
        }
        if (vm.J.Missing.Count > 0) Check(false, "nada faltando no motor", string.Join("; ", vm.J.Missing.Keys));
        vm.LimitMs = 300;
        Console.WriteLine("motor: " + (passed - before) + " testes iguais à JVM");
    }

    static int Bench(string root)
    {
        var vm = EngineVm(root);
        vm.LimitMs = 600000;
        foreach (string name in new[] { "t_bench", "t_benchcalls" })
        {
            for (int i = 0; i < 5; i++) Static(vm, name);                  // warm up
            long best = long.MaxValue;
            for (int i = 0; i < 7; i++)
            {
#if DROID_COUNT
                vm.Steps = 0;
#endif
                var clock = Stopwatch.StartNew();
                Static(vm, name);
                best = Math.Min(best, clock.Elapsed.Ticks / 10);
            }
#if DROID_COUNT
            Console.WriteLine(name + " instruções: " + vm.Steps);
#endif
            Console.WriteLine(name + ": " + best / 1000.0 + " ms");
        }
        return 0;
    }

    // ---- demo.apk ----

    static View ById(AppRun app, string kind, int nth = 0) { return FakeHost.All(app.Top.Content).Where(v => v.Kind == kind).ElementAt(nth); }
    static View ByText(AppRun app, string start) { return FakeHost.All(app.Top.Content).First(v => v.Text.StartsWith(start)); }
    static bool Has(AppRun app, string text) { return FakeHost.All(app.Top.Content).Any(v => v.Text == text); }

    static void Demo(string root)
    {
        int before = passed;
        byte[] apk = File.ReadAllBytes(Path.Combine(root, "demo/demo.apk"));
        var info = AppRun.Inspect(apk);
        Eq("fun.meulab.demo", info.Package, "pacote");
        Eq("1.0", info.Version, "versão");
        Eq(19, info.MinSdk, "minSdk");
        var host = new FakeHost { Language = "en" };
        var app = new AppRun(apk, host);
        app.Start();
        Check(host.Shown == app.Top && app.Top != null, "a tela apareceu");
        Eq("Lumia demo", app.Top.Title, "título");
        Check(Has(app, "Tapped 0 times"), "contagem inicial", FakeHost.Tree(app.Top.Content));
        var title = ByText(app, "Lumia demo");
        Eq(28.0, title.TextSize, "textSize do título");
        Eq((uint?)0xff0078d7, title.TextColor, "cor do título");
        Eq(12.0, ById(app, "LinearLayout").Padding[0], "padding em dp");
        var tap = ByText(app, "Tap me");
        for (int i = 0; i < 3; i++) tap.Click();
        Check(Has(app, "Tapped 3 times"), "contagem sobe");
        Check(Encoding.UTF8.GetString(host.Files["prefs/demo.txt"]).Contains("count\t3"), "contagem gravada");

        var sum = ByText(app, "A + B");
        ById(app, "EditText", 0).Typed("1.5");
        ById(app, "EditText", 1).Typed("2");
        sum.Click();
        Check(Has(app, "3.50"), "1.5+2", FakeHost.Tree(app.Top.Content));
        ById(app, "EditText", 1).Typed("x");
        sum.Click();
        Eq("Digite dois números", host.Toasts.LastOrDefault(), "aviso de número inválido");

        ByText(app, "Calcular primos").Click();
        Check(Has(app, "669 primos, o último é 4999"), "primos até 5000", FakeHost.Tree(app.Top.Content));
        var box = ById(app, "CheckBox");
        box.CheckedByUser(false);
        Check(!box.Checked, "caixa desmarcada");
        ByText(app, "Calcular primos").Click();
        Check(Has(app, "95 primos, o último é 499"), "primos até 500");
        host.Wait(299);
        Check(!Has(app, "pronto"), "ainda não passou o tempo");
        host.Wait(2);
        Check(Has(app, "pronto"), "Handler.postDelayed");

        var main = app.Top;
        ByText(app, "Notes").Click();
        Check(app.Top != main && host.Shown == app.Top, "segunda tela");
        Eq("Notes", app.Top.Title, "título da segunda tela");
        Check(Has(app, "Veio de: 3"), "o extra chegou", FakeHost.Tree(app.Top.Content));
        Eq((uint?)0xff008a74, ByText(app, "Veio de").TextColor, "Color.rgb");
        var list = ById(app, "ListView");
        Eq(3, list.Count(), "linhas");
        Eq("Clima 10|Rádio 20|Avião 30", string.Join("|", Enumerable.Range(0, 3).Select(i => list.Row(i).Text)), "lista em ordem");
        list.ItemClick(1);
        Check(Has(app, "Rádio 20 = 20"), "texto do item tocado");
        ByText(app, "Voltar").Click();
        Check(app.Top == main && host.Shown == main, "Voltar retorna");
        Check(!app.Back(), "Voltar na primeira tela sai");
        Check(host.Exited, "Exit chamado");
        Check(app.Vm.J.Missing.Count == 0, "nada faltando no demo", string.Join("; ", app.Vm.J.Missing.Keys));

        var again = new AppRun(apk, new FakeHost { Language = "pt", Files = { { "prefs/demo.txt", host.Files["prefs/demo.txt"] } } });
        again.Start();
        Check(FakeHost.All(again.Top.Content).Any(v => v.Text.Contains("3") && v.Kind == "TextView"), "a contagem volta ao reabrir", FakeHost.Tree(again.Top.Content));
        Console.WriteLine("demo.apk: " + (passed - before) + " verificações");
    }

    // ---- lab.apk ----

    static void Lab(string root)
    {
        int before = passed;
        byte[] apk = File.ReadAllBytes(Path.Combine(root, "demo/lab/lab.apk"));
        var host = new FakeHost { Language = "en" };
        var app = new AppRun(apk, host);
        app.Start();
        var main = app.Top;
        Func<string> log = () => FakeHost.All(main.Content).Last(v => v.Kind == "TextView").Text;
        Action<string> said = line => Check(log().Split('\n').Contains(line), "registro \"" + line + "\"", log());

        said("app=yes");
        said("1 item 3 items 42 a & b|c 3 fun.meulab.lab 19 1");
        said("2 2.5xtruetrue é-7 [\"g\",2] sem 5");
        said("[primeira][segunda]linha um 1 faltou");
        host.Wait(50);
        said("fruta uva uva");
        said("progresso 6"); said("soma 6"); said("thread"); said("msg 5 6"); said("tick 300");
        host.Wait(3000);
        said("tick 200"); said("tick 100"); said("fim"); said("timer 1"); said("timer 2");
        Check(!log().Contains("timer 3"), "Timer.cancel");

        // theme, styles, include, picture
        Eq((uint?)0xffffffff, main.Content.Background, "tema claro: fundo branco");
        var head = ByText(app, "Laboratório");
        Eq(24.0, head.TextSize, "estilo: tamanho");
        Check(head.Bold, "estilo: negrito");
        Eq((uint?)0xff223344, head.TextColor, "estilo filho: cor");
        Eq((uint?)0xff000000, ByText(app, "Diálogo").TextColor, "tema claro: texto preto");
        var pic = ById(app, "ImageView");
        Eq("8x8", pic.Width + "x" + pic.Height, "imagem com tamanho em dp");

        ById(app, "EditText").Typed("oi");
        Check(Has(app, "eco: oi"), "TextWatcher");
        var spin = ById(app, "Spinner");
        Eq(3, spin.Count(), "entries do Spinner");
        spin.ItemSelected(2);
        said("fruta açaí açaí");
        View r1 = ById(app, "RadioButton", 0), r2 = ById(app, "RadioButton", 1);
        r2.CheckedByUser(true); said("radio 2");
        r1.CheckedByUser(true); said("radio 1");
        Check(r1.Checked && !r2.Checked, "um rádio por vez");
        ById(app, "SeekBar").Slid(7); said("seek 7 true");

        ByText(app, "Diálogo").Click();
        var dialog = host.Dialogs.Last();
        Eq("Cor|Escolha|Azul|Cancel", dialog.Title + "|" + dialog.Message + "|" + dialog.Yes + "|" + dialog.No, "diálogo");
        dialog.Chosen(-1); said("azul -1");

        // canvas and touches
        var board = FakeHost.All(main.Content).First(v => v.Draw != null);
        var ops = board.Draw(200, 100);
        Eq("clear rect oval rect text path line path image round", string.Join(" ", ops.Select(o => o.Kind)), "operações do Canvas");
        if (ops.Count == 10)
        {
            Eq("0,0,100,100", ops[1].X + "," + ops[1].Y + "," + ops[1].W + "," + ops[1].H, "drawRect");
            Eq("100,50,20,10", ops[3].X + "," + ops[3].Y + "," + ops[3].W + "," + ops[3].H, "translate e scale");
            Check(Math.Abs(ops[4].Angle - 90) < 0.01 && Math.Abs(ops[4].X - 100) < 0.01 && Math.Abs(ops[4].Y - 52) < 0.01 && ops[4].Size == 40, "texto girado", ops[4].X + "," + ops[4].Y + "," + ops[4].Angle);
            Eq("0,0,200,100", ops[6].X + "," + ops[6].Y + "," + ops[6].W + "," + ops[6].H, "drawLine");
            Eq(3.0, ops[6].Stroke, "espessura");
            Eq("30,40,8,8", ops[8].X + "," + ops[8].Y + "," + ops[8].W + "," + ops[8].H, "drawBitmap");
        }
        var touched = new List<string>();
        board.Changed += (v, what) => touched.Add(what);
        Check(board.Pointer(0, 50, 60), "toque aceito");
        Check(touched.Contains("draw"), "invalidate");
        var circle = board.Draw(200, 100)[2];
        Eq("45,55", circle.X + "," + circle.Y, "círculo no toque");

        // a screen for a result
        ByText(app, "Perguntar").Click();
        Check(app.Top != main, "abriu a pergunta");
        Eq("Pergunta", app.Top.Title, "título da pergunta");
        Check(Has(app, "Nome?"), "Bundle extra");
        ById(app, "EditText").Typed("Ana");
        ByText(app, "OK").Click();
        Check(app.Top == main, "voltou");
        said("resultado 7 true Ana"); said("pause"); said("resume");

        Eq("Limpar|Sobre|Extra", string.Join("|", main.Menu.Select(m => m.Title)), "menu");
        app.MenuItem(99);
        Eq("Extra", host.Toasts.LastOrDefault(), "item do menu");
        app.MenuItem(main.Menu[0].Id);
        Eq("", log(), "Limpar");
        app.Pause(); app.Resume();
        said("pause"); said("resume");

        // a list with its own adapter
        ByText(app, "Linhas").Click();
        Check(app.Top.Content.Background == null, "tema escuro fica como está");
        var list = ById(app, "ListView");
        Eq(3, list.Count(), "BaseAdapter");
        var row = list.Row(1);
        Eq("b 0", row.Kids[0].Text, "getView");
        int rows = 0;
        list.Changed += (v, what) => { if (what == "rows") rows++; };
        row.Kids[1].Click();
        Check(rows == 1, "notifyDataSetChanged", rows);
        Eq("b 1", list.Row(1).Kids[0].Text, "linha atualizada");
        list.ItemClick(2);
        Eq("linha 2|id 102", string.Join("|", list.Row(0).Kids.Select(k => k.Text)), "SimpleAdapter");
        Check(app.Back(), "Voltar da lista");
        Eq("saindo", host.Toasts.LastOrDefault(), "onBackPressed");
        Check(app.Top == main, "de volta ao começo");
        Check(app.Vm.J.Missing.Count == 0, "nada faltando no lab", string.Join("; ", app.Vm.J.Missing.Keys));
        Console.WriteLine("lab.apk: " + (passed - before) + " verificações");
    }

    // ---- any APK ----

    static int Open(string path)
    {
        byte[] apk = File.ReadAllBytes(path);
        var host = new FakeHost { Language = "pt" };
        AppRun app = null;
        int code = 0;
        try
        {
            var info = AppRun.Inspect(apk);
            Console.WriteLine(info.Label + " (" + info.Package + ") " + info.Version + ", minSdk " + info.MinSdk
                + (info.Kotlin ? ", Kotlin" : "") + (info.AndroidX ? ", AndroidX" : "") + (info.NativeLibs.Count > 0 ? ", " + info.NativeLibs.Count + " bibliotecas nativas" : ""));
            app = new AppRun(apk, host);
            app.Start();
            host.Wait(3000);
            if (app.Top == null) Console.WriteLine("(nenhuma tela)");
            else
            {
                Console.WriteLine("--- " + app.Top.Title);
                Console.Write(FakeHost.Tree(app.Top.Content));
                foreach (var m in app.Top.Menu) Console.WriteLine("menu: " + m.Title);
                foreach (var v in FakeHost.All(app.Top.Content).Where(v => v.Draw != null))
                    Console.WriteLine("canvas: " + v.Draw(360, 640).Count + " operações");
            }
        }
        catch (Exception e) { Console.WriteLine("ERRO: " + e.Message + (e is JavaThrow || e is Stopped ? "" : "\n" + e.StackTrace)); code = 1; }
        foreach (string t in host.Toasts) Console.WriteLine("toast: " + t);
        foreach (var d in host.Dialogs) Console.WriteLine("diálogo: " + d.Title + " - " + d.Message);
        if (app != null && app.Vm != null)
        {
            Console.WriteLine("--- faltando (" + app.Vm.J.Missing.Count + ")");
            foreach (var m in app.Vm.J.Missing) Console.WriteLine("  " + m.Key + (m.Value > 1 ? " x" + m.Value : ""));
            foreach (string line in app.Vm.J.Log.Take(30)) Console.WriteLine("log: " + line);
        }
        return code;
    }
}
