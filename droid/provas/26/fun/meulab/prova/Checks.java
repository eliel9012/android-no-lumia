package fun.meulab.prova;

import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.graphics.Color;
import android.widget.TextView;
import java.time.*;
import java.time.format.DateTimeFormatter;
import java.time.temporal.ChronoUnit;
import java.util.Base64;

/** Android 8: java.time, notification channels, and dex files that build strings through invoke-custom. */
class Checks extends ProvaActivity {
    static void run(ProvaActivity a) {
        LocalDate d = LocalDate.of(2026, 12, 28);
        check("LocalDate", "2026-12-28 MONDAY 362", () -> d + " " + d.getDayOfWeek() + " " + d.getDayOfYear());
        check("plus", "2027-01-31", () -> d.plusMonths(1).withDayOfMonth(31));
        check("fim do mês", "2024-02-29", () -> LocalDate.of(2024, 1, 31).plusMonths(1));
        check("Period", "P1Y2M3D", () -> Period.between(LocalDate.of(2020, 1, 1), LocalDate.of(2021, 3, 4)));
        check("ChronoUnit", "362", () -> ChronoUnit.DAYS.between(LocalDate.of(2025, 12, 31), d));
        check("compare", "true false", () -> d.isAfter(LocalDate.MIN) + " " + d.isLeapYear());
        check("LocalTime", "09:05 10:35:00", () -> LocalTime.of(9, 5) + " " + LocalTime.of(9, 5).plusMinutes(90).format(DateTimeFormatter.ofPattern("HH:mm:ss")));
        check("LocalDateTime", "2026-12-28T09:05", () -> LocalDateTime.of(d, LocalTime.of(9, 5)));
        check("parse", "2026-12-28", () -> LocalDate.parse("28/12/2026", DateTimeFormatter.ofPattern("dd/MM/yyyy")));
        check("Duration", "PT1H30M 90", () -> Duration.ofMinutes(90) + " " + Duration.ofMinutes(90).toMinutes());
        check("Instant", "1970-01-01T00:00:10Z", () -> Instant.ofEpochSecond(10));
        check("ZonedDateTime", "2026-12-28T12:00Z", () -> ZonedDateTime.of(d, LocalTime.NOON, ZoneOffset.UTC));
        check("ZoneOffset", "-03:00", () -> ZoneOffset.ofHours(-3));
        check("Base64 java", "b2k=", () -> Base64.getEncoder().encodeToString("oi".getBytes()));
        check("concat", "a1true2.5", () -> { int i = a.getTitle().length() * 0 + 1; return "a" + i + (i == 1) + 2.5; });
        check("canal", "Avisos 3", () -> { NotificationManager m = a.getSystemService(NotificationManager.class); m.createNotificationChannel(new NotificationChannel("c", "Avisos", NotificationManager.IMPORTANCE_DEFAULT)); return m.getNotificationChannel("c").getName() + " " + m.getNotificationChannel("c").getImportance(); });
        check("Color.valueOf", "1.0", () -> Color.valueOf(Color.RED).red());
        check("tooltip", "dica", () -> { TextView t = new TextView(a); t.setTooltipText("dica"); return t.getTooltipText(); });
        check("autosize", "1", () -> { TextView t = new TextView(a); t.setAutoSizeTextTypeWithDefaults(TextView.AUTO_SIZE_TEXT_TYPE_UNIFORM); return t.getAutoSizeTextType(); });
        check("requireViewById", "true", () -> { try { a.findViewById(android.R.id.content).getTag(); return true; } catch (RuntimeException e) { return e; } });
    }
}
