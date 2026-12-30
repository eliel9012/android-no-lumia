import java.io.*;
import java.lang.reflect.*;
import java.nio.charset.StandardCharsets;
import java.util.*;

/** Runs on the Mac's JVM to write what each test must give. © Eliel 2026 */
public class Oracle {
    public static void main(String[] args) throws Exception {
        List<Method> tests = new ArrayList<>();
        for (Method m : Engine.class.getDeclaredMethods()) if (m.getName().startsWith("t_")) tests.add(m);
        tests.sort(Comparator.comparing(Method::getName));
        try (PrintStream out = new PrintStream(args[0], "UTF-8")) {
            for (Method m : tests) out.println(m.getName() + "\t" + Base64.getEncoder().encodeToString(((String) m.invoke(null)).getBytes(StandardCharsets.UTF_8)));
        }
    }
}
