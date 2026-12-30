package fun.meulab.demo;

import android.app.Activity;
import android.content.Intent;
import android.content.SharedPreferences;
import android.os.Bundle;
import android.os.Handler;
import android.view.View;
import android.widget.*;
import java.util.*;

/** Exercises what a small Android app of 2012 uses. © Eliel 2026 */
public class MainActivity extends Activity {
    private int count;
    private TextView label, result;
    private SharedPreferences prefs;

    @Override protected void onCreate(Bundle state) {
        super.onCreate(state);
        setContentView(R.layout.main);
        label = (TextView) findViewById(R.id.count);
        result = (TextView) findViewById(R.id.result);
        prefs = getSharedPreferences("demo", MODE_PRIVATE);
        count = prefs.getInt("count", 0);
        show();
        findViewById(R.id.tap).setOnClickListener(new View.OnClickListener() {
            @Override public void onClick(View v) { count++; show(); prefs.edit().putInt("count", count).apply(); }
        });
        final CheckBox check = (CheckBox) findViewById(R.id.check);
        findViewById(R.id.primes).setOnClickListener(v -> {
            int limit = check.isChecked() ? 5000 : 500;
            List<Integer> found = primes(limit);
            result.setText(found.size() + " primos, o último é " + found.get(found.size() - 1));
        });
        findViewById(R.id.open).setOnClickListener(v -> {
            Intent i = new Intent(this, ListActivity.class);
            i.putExtra("count", count);
            startActivity(i);
        });
        new Handler().postDelayed(() -> result.setText("pronto"), 300);
    }

    private void show() { label.setText(getString(R.string.count, count)); }

    /** Named in the layout with android:onClick. */
    public void sum(View v) {
        try {
            double a = number(R.id.a), b = number(R.id.b);
            result.setText(String.format(Locale.US, "%.2f", a + b));
        } catch (NumberFormatException e) {
            Toast.makeText(this, "Digite dois números", Toast.LENGTH_SHORT).show();
        }
    }

    private double number(int id) { return Double.parseDouble(((EditText) findViewById(id)).getText().toString().trim()); }

    static List<Integer> primes(int limit) {
        boolean[] composite = new boolean[limit + 1];
        List<Integer> out = new ArrayList<>();
        for (int i = 2; i <= limit; i++) {
            if (composite[i]) continue;
            out.add(i);
            for (long j = (long) i * i; j <= limit; j += i) composite[(int) j] = true;
        }
        return out;
    }
}
