package fun.meulab.lab;

import android.app.*;
import android.content.*;
import android.os.*;
import android.text.*;
import android.view.*;
import android.widget.*;
import java.io.*;
import java.util.*;
import org.json.*;

public class MainActivity extends Activity {
    private TextView out, echo;
    private final StringBuilder log = new StringBuilder();

    private void say(String s) { log.append(s).append('\n'); out.setText(log); }

    @Override protected void onCreate(Bundle state) {
        super.onCreate(state);
        setContentView(R.layout.main);
        out = (TextView) findViewById(R.id.out);
        echo = (TextView) findViewById(R.id.echo);
        say("app=" + LabApp.started);
        ((EditText) findViewById(R.id.input)).addTextChangedListener(new TextWatcher() {
            public void beforeTextChanged(CharSequence s, int a, int b, int c) { }
            public void onTextChanged(CharSequence s, int a, int b, int c) { }
            public void afterTextChanged(Editable e) { echo.setText("eco: " + e.toString()); }
        });
        ((Spinner) findViewById(R.id.spin)).setOnItemSelectedListener(new AdapterView.OnItemSelectedListener() {
            public void onItemSelected(AdapterView<?> p, View v, int at, long id) { say("fruta " + p.getItemAtPosition(at) + " " + ((TextView) v).getText()); }
            public void onNothingSelected(AdapterView<?> p) { }
        });
        ((RadioGroup) findViewById(R.id.group)).setOnCheckedChangeListener((g, id) -> say("radio " + (id == R.id.r2 ? 2 : 1)));
        ((SeekBar) findViewById(R.id.seek)).setOnSeekBarChangeListener(new SeekBar.OnSeekBarChangeListener() {
            public void onProgressChanged(SeekBar s, int p, boolean user) { say("seek " + p + " " + user); }
            public void onStartTrackingTouch(SeekBar s) { }
            public void onStopTrackingTouch(SeekBar s) { }
        });
        findViewById(R.id.dialog).setOnClickListener(v -> new AlertDialog.Builder(this).setTitle("Cor").setMessage("Escolha")
            .setPositiveButton("Azul", (d, w) -> say("azul " + w)).setNegativeButton(android.R.string.cancel, (d, w) -> say("cancelou " + w)).show());
        findViewById(R.id.ask).setOnClickListener(v -> startActivityForResult(new Intent(this, AskActivity.class).putExtra("q", "Nome?"), 7));
        findViewById(R.id.rows).setOnClickListener(v -> startActivity(new Intent(this, Rows.class)));
        say(json());
        say(files());
        Resources_();
        new AsyncTask<Integer, Integer, String>() {
            @Override protected String doInBackground(Integer... n) { int sum = 0; for (int i : n) sum += i; publishProgress(sum); return "soma " + sum; }
            @Override protected void onProgressUpdate(Integer... p) { say("progresso " + p[0]); }
            @Override protected void onPostExecute(String r) { say(r); }
        }.execute(1, 2, 3);
        new Thread(() -> { final String t = "thread"; runOnUiThread(() -> say(t)); }).start();
        new Handler(new Handler.Callback() {
            public boolean handleMessage(Message m) { say("msg " + m.what + " " + m.arg1); return true; }
        }).obtainMessage(5, 6, 0).sendToTarget();
        new CountDownTimer(300, 100) {
            public void onTick(long left) { say("tick " + left); }
            public void onFinish() { say("fim"); }
        }.start();
        final Timer timer = new Timer();
        timer.schedule(new TimerTask() { int n; public void run() { say("timer " + ++n); if (n == 2) timer.cancel(); } }, 1000, 1000);
    }

    private void Resources_() {
        say(getResources().getQuantityString(R.plurals.items, 1, 1) + " " + getResources().getQuantityString(R.plurals.items, 3, 3) + " " + getResources().getInteger(R.integer.answer)
            + " " + Html.fromHtml("<b>a</b> &amp; b<br>c").toString().replace("\n", "|") + " " + getResources().getStringArray(R.array.fruits).length + " " + getPackageName() + " " + Build.VERSION.SDK_INT + " " + (int) getResources().getDisplayMetrics().density);
    }

    private String json() {
        try {
            JSONObject o = new JSONObject("{\"a\":1,\"b\":[1,2.5,\"x\",true,null],\"c\":{\"d\":\"é\\n\"}}");
            o.put("e", 7).put("f", new JSONArray().put("g").put(2.0));
            JSONArray b = o.getJSONArray("b");
            String r = o.getInt("a") + b.getInt(0) + " " + b.getDouble(1) + b.getString(2) + b.getBoolean(3) + b.isNull(4) + " " + o.getJSONObject("c").getString("d").trim() + o.optString("zz", "-") + o.optInt("e") + " " + o.getJSONArray("f").toString();
            try { o.getString("nada"); } catch (JSONException x) { r += " sem"; }
            return r + " " + new JSONObject(o.toString()).length();
        } catch (JSONException x) { return "erro " + x.getMessage(); }
    }

    private String files() {
        try {
            PrintWriter w = new PrintWriter(openFileOutput("notas.txt", MODE_PRIVATE));
            w.println("primeira"); w.print("segunda"); w.close();
            BufferedReader r = new BufferedReader(new InputStreamReader(openFileInput("notas.txt")));
            String all = ""; for (String line; (line = r.readLine()) != null; ) all += "[" + line + "]";
            BufferedReader a = new BufferedReader(new InputStreamReader(getAssets().open("data.txt"), "UTF-8"));
            all += a.readLine() + " " + fileList().length;
            try { openFileInput("nada"); } catch (FileNotFoundException x) { all += " faltou"; }
            return all;
        } catch (IOException x) { return "erro " + x; }
    }

    @Override protected void onActivityResult(int request, int result, Intent data) {
        say("resultado " + request + " " + (result == RESULT_OK) + " " + (data == null ? "-" : data.getStringExtra("name")));
    }

    @Override protected void onResume() { super.onResume(); if (out != null) say("resume"); }
    @Override protected void onPause() { super.onPause(); say("pause"); }

    @Override public boolean onCreateOptionsMenu(Menu menu) { getMenuInflater().inflate(R.menu.main, menu); menu.add(0, 99, 0, "Extra"); return true; }
    @Override public boolean onOptionsItemSelected(MenuItem item) {
        if (item.getItemId() == R.id.clear) { log.setLength(0); out.setText(""); }
        else Toast.makeText(this, item.getTitle(), Toast.LENGTH_LONG).show();
        return true;
    }
}
