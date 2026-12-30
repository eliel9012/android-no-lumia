package fun.meulab.lab;

import android.app.ListActivity;
import android.os.Bundle;
import android.view.*;
import android.widget.*;
import java.util.*;

public class Rows extends ListActivity {
    private final int[] counts = new int[3];
    private final String[] names = {"a", "b", "c"};

    static class Holder { TextView name; }

    private class Mine extends BaseAdapter {
        public int getCount() { return names.length; }
        public Object getItem(int i) { return names[i]; }
        public long getItemId(int i) { return i + 100; }
        public View getView(final int i, View reuse, ViewGroup parent) {
            Holder h;
            if (reuse == null) {
                reuse = LayoutInflater.from(Rows.this).inflate(R.layout.row, parent, false);
                h = new Holder(); h.name = (TextView) reuse.findViewById(R.id.name); reuse.setTag(h);
            } else h = (Holder) reuse.getTag();
            h.name.setText(names[i] + " " + counts[i]);
            reuse.findViewById(R.id.plus).setOnClickListener(v -> { counts[i]++; notifyDataSetChanged(); });
            return reuse;
        }
    }

    @Override protected void onCreate(Bundle state) {
        super.onCreate(state);
        setListAdapter(new Mine());
    }

    @Override protected void onListItemClick(ListView l, View v, int at, long id) {
        List<Map<String, String>> data = new ArrayList<>();
        Map<String, String> m = new HashMap<>();
        m.put("t", "linha " + at); m.put("s", "id " + id);
        data.add(m);
        setListAdapter(new SimpleAdapter(this, data, android.R.layout.simple_list_item_2, new String[]{"t", "s"}, new int[]{android.R.id.text1, android.R.id.text2}));
    }

    @Override public void onBackPressed() {
        Toast.makeText(this, "saindo", Toast.LENGTH_SHORT).show();
        super.onBackPressed();
    }
}
