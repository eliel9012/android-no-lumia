package fun.meulab.lab;

public class LabApp extends android.app.Application {
    static String started = "no";
    @Override public void onCreate() { super.onCreate(); started = "yes"; }
}
