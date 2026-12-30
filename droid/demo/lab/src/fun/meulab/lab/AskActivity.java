package fun.meulab.lab;

import android.app.Activity;
import android.content.Intent;
import android.os.Bundle;
import android.widget.*;

public class AskActivity extends Activity {
    @Override protected void onCreate(Bundle state) {
        super.onCreate(state);
        LinearLayout root = new LinearLayout(this);
        root.setOrientation(LinearLayout.VERTICAL);
        TextView q = new TextView(this);
        q.setText(getIntent().getExtras().getString("q"));
        final EditText name = new EditText(this);
        Button ok = new Button(this);
        ok.setText("OK");
        ok.setOnClickListener(v -> { setResult(RESULT_OK, new Intent().putExtra("name", name.getText().toString())); finish(); });
        root.addView(q); root.addView(name); root.addView(ok);
        setContentView(root);
    }
}
