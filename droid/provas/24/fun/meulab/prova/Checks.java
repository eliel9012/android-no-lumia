package fun.meulab.prova;

import java.util.*;
import java.util.concurrent.CompletableFuture;
import java.util.concurrent.ConcurrentHashMap;
import java.util.function.*;
import java.util.stream.*;

/** Android 7: Java 8, with default and static interface methods, streams and functions. */
class Checks extends ProvaActivity {
    interface Saudacao { String nome(); default String oi() { return "oi " + nome(); } static Saudacao de(String s) { return () -> s; } }
    static class Gente { final String n; final int i; Gente(String n, int i) { this.n = n; this.i = i; } String n() { return n; } int i() { return i; } }

    static void run(ProvaActivity a) {
        List<Gente> g = Arrays.asList(new Gente("Ana", 30), new Gente("Bia", 20), new Gente("Caio", 30));
        check("default method", "oi eu", () -> Saudacao.de("eu").oi());
        check("getOrDefault", "9", () -> new HashMap<String, Integer>().getOrDefault("x", 9));
        check("computeIfAbsent", "{a=[1, 2]}", () -> { Map<String, List<Integer>> m = new HashMap<>(); m.computeIfAbsent("a", k -> new ArrayList<>()).add(1); m.computeIfAbsent("a", k -> new ArrayList<>()).add(2); return m; });
        check("merge", "{a=3}", () -> { Map<String, Integer> m = new HashMap<>(); m.merge("a", 1, Integer::sum); m.merge("a", 2, Integer::sum); return m; });
        check("replaceAll", "[2, 4]", () -> { List<Integer> l = new ArrayList<>(Arrays.asList(1, 2)); l.replaceAll(x -> x * 2); return l; });
        check("removeIf", "[1, 3]", () -> { List<Integer> l = new ArrayList<>(Arrays.asList(1, 2, 3)); l.removeIf(x -> x % 2 == 0); return l; });
        check("Map.forEach", "a1b2", () -> { StringBuilder s = new StringBuilder(); Map<String, Integer> m = new TreeMap<>(); m.put("b", 2); m.put("a", 1); m.forEach((k, v) -> s.append(k).append(v)); return s; });
        check("filter map", "[A, C]", () -> g.stream().filter(p -> p.i() == 30).map(p -> p.n().substring(0, 1)).collect(Collectors.toList()));
        check("sum", "80", () -> g.stream().mapToInt(Gente::i).sum());
        check("average", "26.666666666666668", () -> g.stream().mapToInt(Gente::i).average().getAsDouble());
        check("joining", "<Ana, Bia, Caio>", () -> g.stream().map(Gente::n).collect(Collectors.joining(", ", "<", ">")));
        check("groupingBy", "{20=[Bia], 30=[Ana, Caio]}", () -> g.stream().collect(Collectors.groupingBy(Gente::i, TreeMap::new, Collectors.mapping(Gente::n, Collectors.toList()))));
        check("toMap", "{Ana=30, Bia=20, Caio=30}", () -> new TreeMap<>(g.stream().collect(Collectors.toMap(Gente::n, Gente::i))));
        check("partitioningBy", "{false=1, true=2}", () -> g.stream().collect(Collectors.partitioningBy(p -> p.i() > 25, Collectors.counting())));
        check("comparing", "Bia Ana Caio", () -> g.stream().sorted(Comparator.comparingInt(Gente::i).thenComparing(Gente::n)).map(Gente::n).collect(Collectors.joining(" ")));
        check("reversed", "[3, 2, 1]", () -> Stream.of(1, 3, 2).sorted(Comparator.reverseOrder()).collect(Collectors.toList()));
        check("IntStream", "[0, 1, 4, 9]", () -> Arrays.toString(IntStream.range(0, 4).map(x -> x * x).toArray()));
        check("rangeClosed boxed", "[1, 2, 3]", () -> IntStream.rangeClosed(1, 3).boxed().collect(Collectors.toList()));
        check("reduce", "24", () -> Stream.of(1, 2, 3, 4).reduce(1, (x, y) -> x * y));
        check("iterate limit", "[1, 2, 4, 8]", () -> Stream.iterate(1, x -> x * 2).limit(4).collect(Collectors.toList()));
        check("flatMap distinct", "[1, 2, 3]", () -> Stream.of(Arrays.asList(1, 2), Arrays.asList(2, 3)).flatMap(List::stream).distinct().collect(Collectors.toList()));
        check("match", "true false true", () -> Stream.of(1, 2).anyMatch(x -> x == 2) + " " + Stream.of(1, 2).allMatch(x -> x == 2) + " " + Stream.of(1, 2).noneMatch(x -> x == 3));
        check("skip findFirst", "Optional[3]", () -> Stream.of(1, 2, 3).skip(2).findFirst());
        check("lazy", "1", () -> { int[] n = {0}; Stream.of(1, 2, 3).peek(x -> n[0]++).findFirst(); return n[0]; });
        check("toArray", "2", () -> Stream.of("a", "b").toArray(String[]::new).length);
        check("Optional", "vazio 3 false", () -> Optional.<String>empty().orElse("vazio") + " " + Optional.of("abc").map(String::length).get() + " " + Optional.ofNullable(null).isPresent());
        check("Function", "8 7", () -> { Function<Integer, Integer> d = x -> x * 2, m = x -> x + 1; return d.compose(m).apply(3) + " " + d.andThen(m).apply(3); });
        check("Predicate", "true", () -> { Predicate<String> e = String::isEmpty; return e.negate().and(s -> s.length() == 1).test("a"); });
        check("Supplier/BiFunction", "5", () -> { Supplier<Integer> s = () -> 2; BiFunction<Integer, Integer, Integer> f = Integer::sum; return f.apply(s.get(), 3); });
        check("String.chars", "294", () -> "abc".chars().sum());
        check("String.join", "a-b", () -> String.join("-", Arrays.asList("a", "b")));
        check("StringJoiner", "[a;b]", () -> new StringJoiner(";", "[", "]").add("a").add("b"));
        check("CompletableFuture", "6", () -> CompletableFuture.supplyAsync(() -> 5).thenApply(x -> x + 1).get());
        check("ConcurrentHashMap", "2", () -> { ConcurrentHashMap<String, Integer> m = new ConcurrentHashMap<>(); m.put("a", 1); m.compute("a", (k, v) -> v + 1); return m.get("a"); });
        check("Math exatos", "true 1", () -> { try { Math.addExact(Integer.MAX_VALUE, 1); return false; } catch (ArithmeticException e) { return true + " " + Math.floorMod(-3, 2); } });
        check("icu ausente ok", "true", () -> a.getResources().getConfiguration().getLocales().size() > 0);
        check("multijanela", "false", () -> a.isInMultiWindowMode());
    }
}
