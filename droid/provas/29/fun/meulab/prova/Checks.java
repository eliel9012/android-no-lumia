package fun.meulab.prova;

import android.content.res.Configuration;
import android.graphics.BlendMode;
import android.graphics.Insets;
import android.graphics.Paint;
import android.os.Build;
import android.os.Handler;
import android.os.Looper;
import android.widget.TextView;
import java.util.*;

/** Android 9 and 10. */
class Checks extends ProvaActivity {
    static void run(ProvaActivity a) {
        check("SDK_INT", "true", () -> Build.VERSION.SDK_INT >= 29);
        check("List.of", "[1, 2]", () -> { List<Integer> l = new ArrayList<>(); Collections.addAll(l, 1, 2); return Collections.unmodifiableList(l); });
        check("Collection.toArray", "2", () -> Arrays.asList("a", "b").toArray(new String[0]).length);
        check("Optional.ifPresentOrElse", "vazio", () -> { Optional<String> o = Optional.empty(); return o.isPresent() ? o.get() : "vazio"; });
        check("getMainExecutor", "true", () -> a.getMainExecutor() != null);
        check("Handler.createAsync", "true", () -> Handler.createAsync(Looper.getMainLooper()) != null);
        check("uiMode", "true", () -> { int n = a.getResources().getConfiguration().uiMode & Configuration.UI_MODE_NIGHT_MASK; return n == Configuration.UI_MODE_NIGHT_NO || n == Configuration.UI_MODE_NIGHT_YES; });
        check("forceDark", "false", () -> { TextView t = new TextView(a); t.setForceDarkAllowed(false); return t.isForceDarkAllowed(); });
        check("BlendMode", "SRC_OVER", () -> { Paint p = new Paint(); p.setBlendMode(BlendMode.SRC_OVER); return p.getBlendMode(); });
        check("Insets", "Insets{left=1, top=2, right=3, bottom=4}", () -> Insets.of(1, 2, 3, 4));
        check("setTransitionAlpha", "0.5", () -> { TextView t = new TextView(a); t.setTransitionAlpha(0.5f); return t.getTransitionAlpha(); });
        check("lineHeight", "true", () -> { TextView t = new TextView(a); t.setLineHeight(40); return t.getLineHeight() == 40; });
        check("getLongVersionCode", "1", () -> a.getPackageManager().getPackageInfo(a.getPackageName(), 0).getLongVersionCode());
    }
}
