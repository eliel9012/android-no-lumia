import java.util.*;
import java.util.concurrent.atomic.AtomicInteger;

/**
 * Each t_ method returns a text. The JVM writes expected.txt from the same code the interpreter runs. © Eliel 2026
 */
public class Engine {
    static int si; static long sl; static double sd; static String ss = "início"; static final int[] TABLE = {1, 2, 3, 5, 8, 13, 21, 34};
    int f; long g; float h; double d; char c; byte b; short s; boolean z; String name;

    static int iv(int x) { return x; }
    static long lv(long x) { return x; }
    static float fv(float x) { return x; }
    static double dv(double x) { return x; }

    public static String t_int() {
        int[] v = {0, 1, -1, 7, -13, 100000, Integer.MAX_VALUE, Integer.MIN_VALUE};
        StringBuilder o = new StringBuilder();
        int acc = 0;
        for (int a : v) for (int b : v) {
            acc = acc * 31 + a + b; acc = acc * 31 + (a - b); acc = acc * 31 + a * b;
            if (b != 0) { acc = acc * 31 + a / b; acc = acc * 31 + a % b; }
            acc = acc * 31 + (a & b); acc = acc * 31 + (a | b); acc = acc * 31 + (a ^ b);
            acc = acc * 31 + (a << b); acc = acc * 31 + (a >> b); acc = acc * 31 + (a >>> b);
            int x = a; x += b; x -= 3; x *= b; x &= 0xffff; x |= b; x ^= a; x <<= 3; x >>= 1; x >>>= 2; if (b != 0) { x /= b; x %= 7; }
            acc = acc * 31 + x;
        }
        for (int a : v) o.append(a + 5).append(',').append(a * 1000).append(',').append(1000 - a).append(',').append(a / 7).append(',').append(a % 100).append(',')
            .append(a & 255).append(',').append(a | 64).append(',').append(a ^ -1).append(',').append(a << 4).append(',').append(a >> 3).append(',').append(a >>> 3).append(',').append(-a).append(',').append(~a).append(';');
        return acc + " " + o;
    }

    public static String t_long() {
        long[] v = {0, 1, -1, 1234567890123L, -987654321L, Long.MAX_VALUE, Long.MIN_VALUE, 0x7fffffffL};
        long acc = 0;
        for (long a : v) for (long b : v) {
            acc = acc * 31 + a + b; acc = acc * 31 + (a - b); acc = acc * 31 + a * b;
            if (b != 0) { acc = acc * 31 + a / b; acc = acc * 31 + a % b; }
            acc = acc * 31 + (a & b); acc = acc * 31 + (a | b); acc = acc * 31 + (a ^ b);
            int n = (int) b & 63;
            acc = acc * 31 + (a << n); acc = acc * 31 + (a >> n); acc = acc * 31 + (a >>> n);
            long x = a; x += b; x -= 3; x *= b; x &= 0xffffffffffL; x |= b; x ^= a; x <<= 3; x >>= 1; x >>>= 2; if (b != 0) { x /= b; x %= 7; }
            acc = acc * 31 + x + Long.compare(a, b) + (a < b ? 1 : 0) + (a == b ? 2 : 0);
        }
        return acc + " " + (-v[3]) + " " + (~v[3]) + " " + (int) v[3] + " " + (long) Integer.MIN_VALUE;
    }

    public static String t_float() {
        float[] v = {0f, 1.5f, -2.25f, 1000000f, Float.NaN, Float.POSITIVE_INFINITY};
        StringBuilder o = new StringBuilder();
        for (float a : v) for (float b : v) {
            float r = a + b; o.append((int) (r * 4)).append(' ').append((int) (a - b)).append(' ').append((long) (a * b)).append(' ');
            float q = a / b; o.append((int) q).append(' ').append((int) (a % b)).append(' ');
            float x = a; x += b; x *= 2; x -= b; x /= 3; x %= 5;
            o.append((int) x).append(a < b).append(a > b).append(a == b).append(a <= b).append(a >= b).append(a != b).append(';');
        }
        return o.toString() + (-v[1]) + " " + (double) v[2] + " " + (float) 16777217 + " " + (float) 123456789012345L + " " + fv(0.1f) + " " + 1.0f / 3;
    }

    public static String t_double() {
        double[] v = {0, 1.5, -2.25, 1e18, Double.NaN, Double.NEGATIVE_INFINITY};
        StringBuilder o = new StringBuilder();
        for (double a : v) for (double b : v) {
            o.append((long) (a + b)).append(' ').append((int) (a - b)).append(' ').append((long) (a * b)).append(' ').append((int) (a / b)).append(' ').append((int) (a % b));
            double x = a; x += b; x *= 2; x -= b; x /= 3; x %= 5;
            o.append(' ').append((int) x).append(a < b).append(a > b).append(a == b).append(';');
        }
        return o.toString() + (-v[1]) + " " + (float) 1500000.0 + " " + (double) 7 + " " + (double) 7L + " " + (0.1 + 0.2) + " " + 100.0 + " " + 1e300 * 10 + " " + dv(2.5);
    }

    public static String t_narrow() {
        int[] v = {0, 127, 128, 255, 256, 32767, 32768, 65535, 70000, -129};
        StringBuilder o = new StringBuilder();
        for (int a : v) o.append((byte) a).append(' ').append((short) a).append(' ').append((int) (char) a).append(' ').append((long) a).append(' ').append((float) a).append(' ').append((double) a).append(';');
        return o.toString();
    }

    public static String t_arrays() {
        boolean[] z = {true, false, true}; byte[] b = {1, -2, 3, 127, -128}; char[] c = {'a', 'ç', 'z'}; short[] s = {300, -300}; int[] i = {5, 4, 3, 2, 1}; long[] j = {1L << 40, -5}; float[] f = {1.5f, -1f}; double[] d = {2.5, 3.5, -1};
        String[] t = {"b", "a", "c"}; int[][] m = new int[3][4]; Object[] o = new Object[2];
        for (int x = 0; x < 3; x++) for (int y = 0; y < 4; y++) m[x][y] = x * y;
        z[1] = !z[1]; b[0] += 100; c[0]++; s[0] *= 200; i[2] += 10; j[1] *= 3; f[0] /= 4; d[2] -= 0.5; o[0] = t; o[1] = m;
        Arrays.sort(i); Arrays.sort(t); Arrays.sort(d);
        int[] big = new int[10]; Arrays.fill(big, 7); System.arraycopy(i, 0, big, 2, i.length); int[] copy = Arrays.copyOf(big, 4); int[] cl = i.clone(); cl[0] = 99;
        return "" + z[0] + z[1] + b[0] + b[1] + b[4] + c[0] + c[1] + s[0] + s[1] + Arrays.toString(i) + j[0] + j[1] + f[0] + f[1] + Arrays.toString(d) + Arrays.toString(t)
            + m[2][3] + Arrays.toString(big) + Arrays.toString(copy) + cl[0] + i[0] + TABLE.length + TABLE[7] + new String(c) + String.valueOf(c);
    }

    public static String t_switch() {
        StringBuilder o = new StringBuilder();
        for (int i = -2; i < 9; i++) {
            switch (i) { case 0: o.append('a'); break; case 1: o.append('b'); break; case 2: o.append('c'); break; case 3: o.append('d'); break; case 5: o.append('f'); break; default: o.append('-'); }
            switch (i * 1000) { case -1000: o.append('A'); break; case 0: o.append('B'); break; case 7000: o.append('C'); break; case 8000: o.append('D'); break; default: o.append('.'); }
        }
        String[] words = {"um", "dois", "três", "quatro"};
        for (String w : words) switch (w) { case "um": o.append(1); break; case "dois": o.append(2); break; case "três": o.append(3); break; default: o.append('?'); }
        for (Color k : Color.values()) switch (k) { case RED: o.append("vermelho"); break; case GREEN: o.append("verde"); break; default: o.append(k.name() + k.ordinal()); }
        o.append(Color.valueOf("BLUE")).append(Color.GREEN.compareTo(Color.RED)).append(Color.RED.equals(Color.RED)).append(Color.RED.hex());
        EnumMapLike m = new EnumMapLike(); m.map.put(Color.BLUE, 3); o.append(m.map.get(Color.BLUE));
        return o.toString();
    }
    enum Color { RED, GREEN, BLUE; String hex() { return "#" + ordinal(); } }
    static class EnumMapLike { HashMap<Color, Integer> map = new HashMap<>(); }

    static class Base { protected int k = 2; String who() { return "base"; } String hello() { return "hi " + who(); } static String st() { return "S"; } }
    static class Sub extends Base { int k2 = 3; @Override String who() { return "sub"; } @Override String hello() { return super.hello() + "!" + k + k2; } }
    interface Shape { double area(); default String kind() { return "shape"; } }
    static abstract class Figure implements Shape { public String toString() { return kind() + " " + area(); } }
    static class Square extends Figure { final double side; Square(double s) { side = s; } public double area() { return side * side; } }
    static class Circle extends Figure { public double area() { return 3.0; } public String kind() { return "circle"; } }

    public static String t_objects() {
        Base b = new Sub(); Engine e = new Engine();
        e.f = 1; e.g = 2L << 33; e.h = 1.25f; e.d = -3.5; e.c = 'x'; e.b = -1; e.s = -2; e.z = true; e.name = "n";
        si += 5; sl -= 7; sd += 0.5; ss += "!";
        Object o = b; Shape[] shapes = {new Square(2), new Circle()};
        StringBuilder out = new StringBuilder();
        for (Shape s : shapes) out.append(s).append(';');
        return b.hello() + Sub.st() + (o instanceof Sub) + (o instanceof Base) + (o instanceof Shape) + ((Object) shapes[0] instanceof Shape) + e.f + e.g + e.h + e.d + e.c + e.b + e.s + e.z + e.name + si + sl + sd + ss + out;
    }

    static class MyError extends RuntimeException { final int code; MyError(String m, int code) { super(m); this.code = code; } }
    static void thrower(int what) {
        Object o = null; int[] a = new int[2];
        switch (what) {
            case 0: o.hashCode(); break;
            case 1: a[5] = 1; break;
            case 2: what = 10 / (what - 2); break;
            case 3: Object s = "x"; Integer n = (Integer) s; break;
            case 4: throw new IllegalArgumentException("ruim");
            case 5: throw new MyError("meu", 42);
            case 6: Integer.parseInt("abc"); break;
            case 7: new ArrayList<String>().get(3); break;
            case 8: "abc".substring(5); break;
            case 9: new ArrayList<String>().iterator().next(); break;
            case 10: thrower(10); break;
            case 11: int[] neg = new int[-1]; break;
        }
    }

    public static String t_exceptions() {
        StringBuilder o = new StringBuilder();
        for (int i = 0; i <= 11; i++) {
            try { thrower(i); o.append("ok"); }
            catch (NullPointerException e) { o.append("npe"); }
            catch (ArrayIndexOutOfBoundsException e) { o.append("aioobe"); }
            catch (ArithmeticException e) { o.append("div"); }
            catch (ClassCastException e) { o.append("cce"); }
            catch (MyError e) { o.append(e.getMessage()).append(e.code); }
            catch (NumberFormatException e) { o.append("nfe"); }
            catch (IllegalArgumentException e) { o.append(e.getMessage()); }
            catch (IndexOutOfBoundsException e) { o.append("ioobe"); }
            catch (NoSuchElementException e) { o.append("nsee"); }
            catch (StackOverflowError e) { o.append("so"); }
            catch (Throwable e) { o.append("t"); }
            finally { o.append(';'); }
        }
        try { try { throw new Exception("dentro"); } finally { o.append("fin;"); } } catch (Exception e) { o.append(e.getMessage()); }
        try { try { thrower(5); } catch (MyError e) { throw new IllegalStateException("fora", e); } } catch (RuntimeException e) { o.append(e.getMessage()).append(e.getCause().getMessage()); }
        o.append(nested());
        return o.toString();
    }
    static int nested() { int n = 0; for (int i = 0; i < 5; i++) { try { try { if (i % 2 == 0) thrower(2); n += 1; } finally { n += 10; } } catch (ArithmeticException e) { n += 100; } } return n; }

    public static String t_boxing() {
        Integer a = 100, b = 100, c = 1000, d = 1000; Long l = 5L; Double x = 2.5; Character ch = 'q'; Boolean t = true; Float f = 1.5f;
        List<Object> all = new ArrayList<>(); all.add(a); all.add(l); all.add(x); all.add(ch); all.add(t); all.add(f); all.add(null);
        int over = Integer.MAX_VALUE; over++;
        long big = 1L * Integer.MAX_VALUE + 1;
        return "" + (a == b) + c.equals(d) + (c.intValue() == d) + all + over + " " + big + Integer.MIN_VALUE / -1 + Long.MIN_VALUE / -1 + Math.abs(Integer.MIN_VALUE) + -Integer.MIN_VALUE
            + Integer.valueOf("-42") + Integer.parseInt("ff", 16) + Long.parseLong("123456789012") + Double.parseDouble("1e3") + Float.parseFloat("2.5") + Boolean.parseBoolean("TRUE")
            + Integer.toHexString(-1) + Integer.toBinaryString(10) + Long.toString(255, 16) + Integer.compare(1, 2) + a.compareTo(c) + x.intValue() + a.hashCode() + t.hashCode() + Character.isDigit('5') + Character.toUpperCase('a') + Character.getNumericValue('7') + (char) ('a' + 2) + (ch + 1);
    }

    public static String t_format() {
        return String.format(Locale.US, "[%d|%5d|%-5d|%05d|%+d|%,d|%x|%X|%08x]", 42, 42, 42, -42, 42, 1234567, 255, 255, -1)
            + String.format(Locale.US, "[%.2f|%8.3f|%-8.1f|%.0f|%,.2f|%f]", 3.14159, -3.14159, 2.55f, 2.5001, 1234567.891, 1.5)
            + String.format(Locale.US, "[%s|%10s|%-10s|%.2s|%S|%c|%b|%%|%2$s %1$s|%e]", "abc", "abc", "abc", "abc", "abc", 'z', true, 12345.678)
            + String.format(Locale.US, "%n%s %s %s %s", 1.5, 100L, null, new int[0].length);
    }

    public static String t_strings() {
        String s = "  Olá, Mundo! Olá  ";
        StringBuilder b = new StringBuilder("abc"); b.append(1).append(2L).append(1.5f).append(2.0).append('x').append(true).append((String) null).append(new char[]{'y', 'z'}); b.insert(0, "<"); b.reverse(); b.reverse(); b.deleteCharAt(0); b.replace(0, 1, "A"); b.setCharAt(1, 'B');
        String t = s.trim();
        return t + t.length() + t.charAt(2) + t.indexOf("Olá") + t.lastIndexOf("Olá") + t.indexOf('M') + t.substring(5) + t.substring(0, 3) + t.toUpperCase() + t.toLowerCase() + t.contains("Mundo") + t.startsWith("Olá") + t.endsWith("lá")
            + t.replace('l', 'L').replace("Mundo", "Povo") + Arrays.toString(t.split(" ")) + Arrays.toString("a,b,,c,,".split(",")) + "abc".compareTo("abd") + "abc".compareTo("ab") + "ABC".equalsIgnoreCase("abc") + "abc".hashCode() + String.join("-", "a", "b") + "x".concat("y") + "".isEmpty()
            + "a1b22".replaceAll("[0-9]+", "#") + "abc".matches("a.c") + String.valueOf(3.0) + String.valueOf('c') + b + b.length() + b.indexOf("c") + (s == null) + "ab".toCharArray().length + "é".getBytes().length + new String(new char[]{'o', 'k'});
    }

    static class Key implements Comparable<Key> { final String a; final int n; Key(String a, int n) { this.a = a; this.n = n; }
        @Override public boolean equals(Object o) { return o instanceof Key && ((Key) o).a.equals(a) && ((Key) o).n == n; }
        @Override public int hashCode() { return a.hashCode() * 31 + n; }
        @Override public String toString() { return a + n; }
        public int compareTo(Key o) { return n != o.n ? n - o.n : a.compareTo(o.a); } }

    public static String t_collections() {
        HashMap<Key, Integer> m = new HashMap<>();
        String[] names = {"z", "y", "x", "w", "v"};
        for (int i = 0; i < 100; i++) { Key k = new Key(names[i % 5], i % 7); Integer old = m.get(k); m.put(k, old == null ? 1 : old + 1); }
        List<Key> keys = new ArrayList<>(m.keySet()); Collections.sort(keys);
        StringBuilder o = new StringBuilder();
        for (Key k : keys) o.append(k).append('=').append(m.get(k)).append(' ');
        int sum = 0; for (Map.Entry<Key, Integer> e : m.entrySet()) sum += e.getValue() * e.getKey().n;
        o.append(sum).append(m.containsKey(new Key("x", 0))).append(m.size()).append(m.containsValue(3)).append(m.remove(new Key("x", 0))).append(m.size());
        TreeMap<String, Integer> tree = new TreeMap<>(); for (int i = 0; i < names.length; i++) tree.put(names[i], i); o.append(tree).append(tree.firstKey()).append(tree.lastKey());
        Map<Integer, String> linked = new LinkedHashMap<>(); linked.put(3, "c"); linked.put(1, "a"); linked.put(2, "b"); o.append(linked);
        Set<String> set = new HashSet<>(); o.append(set.add("a")).append(set.add("a")).append(set.contains("a")).append(set.size()).append(new TreeSet<>(Arrays.asList(names)));
        List<Integer> l = new ArrayList<>(); for (int i = 0; i < 10; i++) l.add((i * 7) % 10); o.append(l);
        Collections.sort(l); o.append(l); Collections.reverse(l); o.append(l).append(l.indexOf(3)).append(l.contains(11)); l.remove(0); l.remove(Integer.valueOf(3)); l.add(0, 50); l.set(1, 60); o.append(l);
        Collections.sort(l, new Comparator<Integer>() { public int compare(Integer a, Integer b) { return b - a; } }); o.append(l).append(Collections.max(l)).append(Collections.min(l));
        Iterator<Integer> it = l.iterator(); while (it.hasNext()) if (it.next() % 2 == 0) it.remove(); o.append(l);
        LinkedList<String> q = new LinkedList<>(); q.add("a"); q.add("b"); q.addFirst("z"); o.append(q.poll()).append(q.peek()).append(q.removeLast()).append(q);
        Stack<Integer> st = new Stack<>(); st.push(1); st.push(2); o.append(st.peek()).append(st.pop()).append(st.pop()).append(st.isEmpty()).append(st.empty());
        ArrayDeque<Integer> dq = new ArrayDeque<>(); dq.push(1); dq.push(2); dq.add(3); o.append(dq.pop()).append(dq.pollLast()).append(dq.size());
        AtomicInteger at = new AtomicInteger(5); o.append(at.incrementAndGet()).append(at.getAndIncrement()).append(at.get());
        Key[] arr = keys.toArray(new Key[0]); o.append(arr.length).append(arr[0]).append(Objects.hash(1, "a", null)).append(Objects.equals(null, null)).append(l.hashCode()).append(new Key("a", 1).hashCode()).append(Arrays.asList("p", "q"));
        return o.toString();
    }

    public static String t_random() {
        StringBuilder o = new StringBuilder();
        Random r = new Random(42);
        for (int i = 0; i < 5; i++) o.append(r.nextInt()).append(' ').append(r.nextInt(100)).append(' ').append(r.nextInt(64)).append(' ').append(r.nextBoolean()).append(' ').append(r.nextLong()).append(' ').append((int) (r.nextDouble() * 1000000)).append(' ').append((int) (r.nextFloat() * 1000000)).append(' ').append((int) (r.nextGaussian() * 1000000)).append(';');
        List<Integer> l = new ArrayList<>(); for (int i = 0; i < 10; i++) l.add(i); Collections.shuffle(l, new Random(7));
        return o.toString() + l;
    }

    public static String t_math() {
        return "" + Math.abs(-5) + Math.abs(-5L) + Math.abs(-2.5) + Math.max(3, 9) + Math.min(3L, 9L) + Math.max(1.5f, 2f) + Math.round(2.5) + Math.round(-2.5f) + Math.floor(-1.5) + Math.ceil(-1.5) + Math.sqrt(2) + Math.pow(2, 10) + Math.signum(-3.0) + (int) (Math.sin(1) * 1e6) + (int) (Math.atan2(1, 1) * 1e6) + Math.PI + Math.hypot(3, 4) + (int) Math.toDegrees(Math.PI);
    }

    interface Op { int apply(int a, int b); }
    static int fold(Op op, int start, int n) { for (int i = 1; i <= n; i++) start = op.apply(start, i); return start; }
    static int fib(int n) { return n < 2 ? n : fib(n - 1) + fib(n - 2); }
    static long wide(long a, int b, double c, float d, long e, String f, int g, int h) { return a + b + (long) c + (long) d + e + f.length() + g * 10 + h * 100; }

    public static String t_calls() {
        final int k = 3;
        Runnable[] r = new Runnable[1]; final StringBuilder o = new StringBuilder(); r[0] = () -> o.append("run").append(k); r[0].run();
        Comparator<String> by = (a, b) -> a.length() - b.length(); String[] w = {"ccc", "a", "bb"}; Arrays.sort(w, by);
        return o.toString() + fold((a, b) -> a + b * k, 0, 10) + " " + fold(Math::max, 0, 5) + fib(20) + " " + wide(1L << 33, 2, 3.5, 4.5f, -1, "seis", 7, 8) + Arrays.toString(w) + recurse(100);
    }
    static int recurse(int n) { return n == 0 ? 0 : 1 + recurse(n - 1); }

    public static String t_clinit() { return Lazy.v + Lazy.W + Lazy.X + Lazy.Y + " " + Lazy.Z + Lazy.order; }
    static class Lazy { static String order = "a"; static String v; static final String W = "w"; static final long X = -5000000000L; static final double Y = 2.5; static final float Z = 1.5f; static { order += "b"; v = "v" + order; } }

    static class Node { Node next; int v; int get(int x) { return v + x; } }
    static class Odd extends Node { @Override int get(int x) { return v - x; } }

    /** Virtual calls and fields, for the speed figure. */
    public static String t_benchcalls() {
        Node a = new Node(), b = new Odd(); a.v = 3; b.v = 7; a.next = b; b.next = a;
        int acc = 0; Node n = a;
        for (int i = 0; i < 1000000; i++) { acc += n.get(i); n = n.next; }
        return "" + acc;
    }

    /** For the speed figure. */
    public static String t_bench() {
        int acc = 0;
        int[] data = new int[1000];
        for (int n = 0; n < 2000; n++)
            for (int i = 0; i < 1000; i++) { data[i] += i ^ n; acc += data[i] >>> 3; }
        return "" + acc + fib(24);
    }
}
