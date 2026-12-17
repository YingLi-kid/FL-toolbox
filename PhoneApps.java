import android.content.Context;
import android.content.pm.*;
import android.graphics.*;
import android.graphics.drawable.Drawable;
import android.os.Looper;
import android.util.Base64;
import java.io.ByteArrayOutputStream;
import java.nio.charset.StandardCharsets;
import java.util.*;

public final class PhoneApps {
    private static String encode(byte[] bytes) {
        return Base64.encodeToString(bytes, Base64.NO_WRAP);
    }
    private static String icon(ApplicationInfo app, PackageManager pm) {
        Drawable d;
        try {
            d = pm.getResourcesForApplication(app).getDrawableForDensity(app.icon, 240, null);
        } catch (Exception notFound) { d = app.loadIcon(pm); }
        Bitmap b = Bitmap.createBitmap(72, 72, Bitmap.Config.ARGB_8888);
        try {
            d.setBounds(0, 0, 72, 72);
            d.draw(new Canvas(b));
            ByteArrayOutputStream out = new ByteArrayOutputStream();
            b.compress(Bitmap.CompressFormat.PNG, 100, out);
            return encode(out.toByteArray());
        } finally { b.recycle(); }
    }
    public static void main(String[] args) throws Exception {
        if (Looper.getMainLooper()==null) Looper.prepareMainLooper();
        Class<?> type = Class.forName("android.app.ActivityThread");
        Object at = type.getMethod("systemMain").invoke(null);
        Context ctx = (Context)type.getMethod("getSystemContext").invoke(at);
        PackageManager pm = ctx.getPackageManager();
        Set<String> launchable = new HashSet<>();
        android.content.Intent intent = new android.content.Intent(android.content.Intent.ACTION_MAIN);
        intent.addCategory(android.content.Intent.CATEGORY_LAUNCHER);
        for (ResolveInfo entry : pm.queryIntentActivities(intent, 0))
            if(entry.activityInfo!=null) launchable.add(entry.activityInfo.packageName);
        for (ApplicationInfo app : pm.getInstalledApplications(0)) {
            boolean system = (app.flags & (ApplicationInfo.FLAG_SYSTEM | ApplicationInfo.FLAG_UPDATED_SYSTEM_APP)) != 0;
            String kind = !system ? "user" : launchable.contains(app.packageName) ? "app" : "service";
            String title="", png="";
            {
                try { title = encode(app.loadLabel(pm).toString().getBytes(StandardCharsets.UTF_8)); }
                catch (RuntimeException ignored) {}
                if(!system) try { png = icon(app,pm); } catch (RuntimeException ignored) { /* The desktop shows a label fallback. */ }
            }
            String desc="";
            if(system) try {
                CharSequence text=app.loadDescription(pm);
                if(text!=null)desc=encode(text.toString().getBytes(StandardCharsets.UTF_8));
            }catch(RuntimeException ignored){}
            System.out.println("FL1\t"+app.packageName+"\t"+kind+"\t"+title+"\t"+png+"\t"+desc);
        }
        System.out.flush();
    }
}




