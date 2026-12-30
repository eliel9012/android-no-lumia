package fun.meulab.prova;

import android.app.Activity;
import android.os.Bundle;
import android.util.Log;
import android.widget.ScrollView;
import android.widget.TextView;

/** Runs the checks of one Android level and shows them. The same APK on a real Android gives the expected answers. */
public class ProvaActivity extends Activity {
    static final StringBuilder out = new StringBuilder();
    static int ok, bad;

    interface Body { Object run() throws Throwable; }

    static void check(String name, Object expected, Body body) {
        String got;
        try { got = String.valueOf(body.run()); } catch (Throwable e) { got = "!" + e; }
        boolean good = got.equals(String.valueOf(expected));
        if (good) ok++; else bad++;
        String line = (good ? "ok " : "FALHA ") + name + (good ? "" : ": " + got + " (esperado " + expected + ")");
        out.append(line).append('\n');
        Log.i("Prova", line);
    }

    @Override protected void onCreate(Bundle b) {
        super.onCreate(b);
        out.setLength(0); ok = bad = 0;
        Checks.run(this);
        String end = "FIM " + ok + " ok, " + bad + " falhas";
        Log.i("Prova", end);
        TextView t = new TextView(this);
        t.setText(end + "\n\n" + out);
        ScrollView s = new ScrollView(this);
        s.addView(t);
        setContentView(s);
    }
}
