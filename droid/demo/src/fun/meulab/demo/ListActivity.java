package fun.meulab.demo;

import android.app.Activity;
import android.graphics.Color;
import android.os.Bundle;
import android.widget.*;
import java.util.*;

/** A screen built in code, with a list. © Eliel 2026 */
public class ListActivity extends Activity {
    enum Kind { AVIAO, RADIO, CLIMA }

    static class Note implements Comparable<Note> {
        final Kind kind; final int size;
        Note(Kind kind, int size) { this.kind = kind; this.size = size; }
        @Override public int compareTo(Note o) { return size - o.size; }
        @Override public String toString() {
            switch (kind) {
                case AVIAO: return "Avião " + size;
                case RADIO: return "Rádio " + size;
                default: return "Clima " + size;
            }
        }
    }

    @Override protected void onCreate(Bundle state) {
        super.onCreate(state);
        LinearLayout root = new LinearLayout(this);
        root.setOrientation(LinearLayout.VERTICAL);
        final TextView head = new TextView(this);
        head.setText("Veio de: " + getIntent().getIntExtra("count", -1));
        head.setTextColor(Color.rgb(0, 138, 116));
        head.setTextSize(20);
        root.addView(head, new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT));
        final List<Note> notes = new ArrayList<>();
        int size = 30;
        for (Kind k : Kind.values()) { notes.add(new Note(k, size)); size -= 10; }
        Collections.sort(notes);
        Map<String, Integer> sizes = new HashMap<>();
        for (Note n : notes) sizes.put(n.toString(), n.size);
        ListView list = new ListView(this);
        list.setAdapter(new ArrayAdapter<Note>(this, android.R.layout.simple_list_item_1, notes));
        list.setOnItemClickListener((p, v, at, id) -> {
            Note n = notes.get(at);
            head.setText(n + " = " + sizes.get(n.toString()));
        });
        root.addView(list);
        Button back = new Button(this);
        back.setText("Voltar");
        back.setOnClickListener(v -> finish());
        root.addView(back);
        setContentView(root);
    }
}
