package fun.meulab.prova;

import android.graphics.Outline;
import android.os.PersistableBundle;
import android.util.ArrayMap;
import android.util.SparseArray;
import android.view.View;
import android.view.ViewOutlineProvider;
import android.widget.LinearLayout;
import android.widget.TextView;
import android.widget.Toolbar;
import java.util.*;
import java.util.concurrent.*;
import java.util.concurrent.atomic.*;
import java.util.regex.*;

/** Android 5: what the language and the common libraries need. */
class Checks extends ProvaActivity {
    enum Cor { AZUL, VERDE { @Override String nome() { return "v"; } }; String nome() { return "a"; } }
    interface Forma { double area(); }
    static class Quadrado implements Forma, Comparable<Quadrado> {
        final double l; Quadrado(double l) { this.l = l; }
        public double area() { return l * l; }
        public int compareTo(Quadrado o) { return Double.compare(l, o.l); }
        @Override public boolean equals(Object o) { return o instanceof Quadrado && ((Quadrado) o).l == l; }
        @Override public int hashCode() { return (int) l; }
        @Override public String toString() { return "Q" + l; }
    }
    static class Recurso implements AutoCloseable { static int fechados; public void close() { fechados++; } }
    static int fim(StringBuilder s) { try { s.append("t"); throw new IllegalStateException("x"); } catch (IllegalStateException e) { s.append("c"); return 1; } finally { s.append("f"); } }

    static void run(ProvaActivity a) {
        check("enum", "VERDE v 1 AZUL", () -> Cor.VERDE + " " + Cor.VERDE.nome() + " " + Cor.valueOf("VERDE").ordinal() + " " + Cor.values()[0]);
        check("switch enum", "2", () -> { switch (Cor.VERDE) { case AZUL: return 1; default: return 2; } });
        check("EnumMap", "{AZUL=1}", () -> { Map<Cor, Integer> m = new EnumMap<>(Cor.class); m.put(Cor.AZUL, 1); return m; });
        check("finally", "1tcf", () -> { StringBuilder s = new StringBuilder(); int r = fim(s); return r + "" + s; });
        check("try-with-resources", "1", () -> { Recurso.fechados = 0; try (Recurso r = new Recurso()) { r.hashCode(); } return Recurso.fechados; });
        check("overflow", "-2147483648", () -> { int i = Integer.MAX_VALUE; i++; return i; });
        check("long shift", "-1 1 4294967295", () -> (-1L >> 63) + " " + (-1L >>> 63) + " " + (-1L >>> 32));
        check("int cast", "2147483647 0 -1", () -> { double g = 1e20, n = Double.NaN; int c = (byte) 255; return (int) g + " " + (int) n + " " + c; });
        check("float text", "0.1 1.0E10 1.0E-5 100.0", () -> 0.1f + " " + 1e10 + " " + 1e-5 + " " + 100.0);
        check("div zero", "java.lang.ArithmeticException", () -> { try { int z = a.getTitle().length() * 0; return 1 / z; } catch (ArithmeticException e) { return e.getClass().getName(); } });
        check("array bounds", "true", () -> { try { int[][] m = new int[2][3]; return m[1][5]; } catch (ArrayIndexOutOfBoundsException e) { return true; } });
        check("cast", "true", () -> { try { Object o = "s"; return (Integer) o; } catch (ClassCastException e) { return true; } });
        check("switch string", "3", () -> { String s = "tr" + "es"; switch (s) { case "um": return 1; case "tres": return 3; default: return 0; } });
        check("equals app", "true true 1", () -> { Set<Quadrado> s = new HashSet<>(); s.add(new Quadrado(2)); s.add(new Quadrado(2)); return s.contains(new Quadrado(2)) + " " + new Quadrado(3).equals(new Quadrado(3)) + " " + s.size(); });
        check("TreeMap", "{Q1.0=a, Q2.0=b} Q1.0 Q2.0", () -> { TreeMap<Quadrado, String> m = new TreeMap<>(); m.put(new Quadrado(2), "b"); m.put(new Quadrado(1), "a"); return m + " " + m.firstKey() + " " + m.ceilingKey(new Quadrado(1.5)); });
        check("LinkedHashMap", "{z=1, a=2}", () -> { Map<String, Integer> m = new LinkedHashMap<>(); m.put("z", 1); m.put("a", 2); return m; });
        check("PriorityQueue", "1 2 3", () -> { PriorityQueue<Integer> q = new PriorityQueue<>(Arrays.asList(3, 1, 2)); return q.poll() + " " + q.poll() + " " + q.poll(); });
        check("Iterator.remove", "[1, 3]", () -> { List<Integer> l = new ArrayList<>(Arrays.asList(1, 2, 3)); for (Iterator<Integer> i = l.iterator(); i.hasNext(); ) if (i.next() == 2) i.remove(); return l; });
        check("sort estável", "[bb, aa, c]", () -> { List<String> l = new ArrayList<>(Arrays.asList("c", "bb", "aa")); Collections.sort(l, new Comparator<String>() { public int compare(String x, String y) { return y.length() - x.length(); } }); return l; });
        check("binarySearch", "2 -4", () -> Arrays.binarySearch(new int[]{1, 3, 5}, 5) + " " + Collections.binarySearch(Arrays.asList(1, 3, 5), 9));
        check("Random", "0 63 48", () -> { Random r = new Random(42); return r.nextInt(10) + " " + r.nextInt(100) + " " + r.nextInt(50); });
        check("format", "007|  3.14|abc  |FF|1,234", () -> String.format(Locale.US, "%03d|%6.2f|%-5s|%X|%,d", 7, 3.14159, "abc", 255, 1234));
        check("regex", "12 34", () -> { Matcher m = Pattern.compile("(\\d+)-(\\d+)").matcher("a12-34"); return m.find() ? m.group(1) + " " + m.group(2) : "?"; });
        check("split", "[a, , b]", () -> Arrays.toString("a,,b,,".split(",")));
        check("StringTokenizer", "3", () -> new StringTokenizer("a b c").countTokens());
        check("codepoints", "2 1", () -> { String s = "\uD83D\uDE00"; return s.length() + " " + s.codePointCount(0, 2); });
        check("BigInteger", "2432902008176640000", () -> { java.math.BigInteger b = java.math.BigInteger.ONE; for (int i = 2; i <= 20; i++) b = b.multiply(java.math.BigInteger.valueOf(i)); return b; });
        check("BigDecimal", "0.30", () -> new java.math.BigDecimal("0.10").add(new java.math.BigDecimal("0.20")));
        check("Calendar", "2026 11 28 2", () -> { Calendar c = new GregorianCalendar(2026, Calendar.DECEMBER, 28); return c.get(Calendar.YEAR) + " " + c.get(Calendar.MONTH) + " " + c.get(Calendar.DAY_OF_MONTH) + " " + c.get(Calendar.DAY_OF_WEEK); });
        check("SimpleDateFormat", "28/12/2026 09:05", () -> new java.text.SimpleDateFormat("dd/MM/yyyy HH:mm", Locale.US).format(new GregorianCalendar(2026, 11, 28, 9, 5).getTime()));
        check("reflexão", "area 1", () -> { java.lang.reflect.Method m = Forma.class.getMethod("area"); return m.getName() + " " + (int) (double) (Double) m.invoke(new Quadrado(1)); });
        check("ThreadLocal", "7", () -> { ThreadLocal<Integer> t = new ThreadLocal<>(); t.set(7); return t.get(); });
        check("synchronized", "3", () -> { Object k = new Object(); int n = 0; synchronized (k) { n = 3; } return n; });
        check("AtomicReference", "true b", () -> { AtomicReference<String> r = new AtomicReference<>("a"); String v = r.get(); return r.compareAndSet(v, "b") + " " + r.get(); });
        check("Executor", "5", () -> { ExecutorService e = Executors.newSingleThreadExecutor(); Future<Integer> f = e.submit(() -> 5); int v = f.get(); e.shutdown(); return v; });
        check("ByteArrayStream", "4 1", () -> { java.io.ByteArrayOutputStream o = new java.io.ByteArrayOutputStream(); new java.io.DataOutputStream(o).writeInt(1); return o.size() + " " + new java.io.DataInputStream(new java.io.ByteArrayInputStream(o.toByteArray())).readInt(); });
        check("MD5", "900150983cd24fb0", () -> { byte[] d = java.security.MessageDigest.getInstance("MD5").digest("abc".getBytes("UTF-8")); StringBuilder s = new StringBuilder(); for (int i = 0; i < 8; i++) s.append(String.format("%02x", d[i])); return s; });
        check("Base64", "b2zDoQ==", () -> android.util.Base64.encodeToString("ol\u00e1".getBytes("UTF-8"), android.util.Base64.NO_WRAP));
        check("SparseArray", "1 b", () -> { SparseArray<String> s = new SparseArray<>(); s.put(9, "b"); return s.size() + " " + s.get(9); });
        check("ArrayMap", "2", () -> { ArrayMap<String, Integer> m = new ArrayMap<>(); m.put("a", 2); return m.get("a"); });
        check("PersistableBundle", "3", () -> { PersistableBundle p = new PersistableBundle(); p.putInt("a", 3); return p.getInt("a"); });
        check("JSON", "{\"a\":[1,2]} 2", () -> { org.json.JSONObject o = new org.json.JSONObject("{\"a\":[1,2]}"); return o + " " + o.getJSONArray("a").length(); });
        check("elevation", "4.0", () -> { View v = new TextView(a); v.setElevation(4); return v.getElevation(); });
        check("OutlineProvider", "true", () -> { View v = new TextView(a); v.setOutlineProvider(new ViewOutlineProvider() { public void getOutline(View w, Outline o) { } }); v.setClipToOutline(true); return v.getClipToOutline(); });
        check("Toolbar", "oi", () -> { Toolbar t = new Toolbar(a); t.setTitle("oi"); return t.getTitle(); });
        check("getDrawable", "true", () -> a.getDrawable(android.R.drawable.ic_menu_add) != null);
        check("ViewGroup", "2 b", () -> { LinearLayout l = new LinearLayout(a); l.addView(new TextView(a)); TextView t = new TextView(a); t.setText("b"); t.setTag("k"); l.addView(t); return l.getChildCount() + " " + ((TextView) l.findViewWithTag("k")).getText(); });
        check("Handler", "true", () -> new android.os.Handler(android.os.Looper.getMainLooper()).post(() -> { }));
    }
}
