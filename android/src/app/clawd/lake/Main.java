package app.clawd.lake;

import android.app.Activity;
import android.app.WallpaperManager;
import android.content.ComponentName;
import android.content.Intent;
import android.content.SharedPreferences;
import android.os.Bundle;
import android.view.View;
import android.webkit.JavascriptInterface;
import android.webkit.RenderProcessGoneDetail;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.FrameLayout;
import android.widget.Toast;

/** Xem cảnh toàn màn hình, chỉnh cài đặt, đặt làm hình nền. */
public class Main extends Activity {
    private WebView web;
    private SharedPreferences prefs;

    @Override protected void onCreate(Bundle b) {
        super.onCreate(b);
        prefs = getSharedPreferences("wall", MODE_PRIVATE);
        FrameLayout root = new FrameLayout(this);
        web = Page.make(this, "", new Bridge());
        web.setWebViewClient(new WebViewClient() {
            @Override public boolean onRenderProcessGone(WebView v, RenderProcessGoneDetail d) { recreate(); return true; }
        });
        root.addView(web, new FrameLayout.LayoutParams(-1, -1));
        setContentView(root);
    }
    /** Các nút trong bảng cài đặt của trang gọi vào đây (chạy ngoài luồng giao diện). */
    private final class Bridge {
        @JavascriptInterface public boolean sound() { return prefs.getBoolean("sound", false); }
        @JavascriptInterface public void setSound(boolean on) { prefs.edit().putBoolean("sound", on).apply(); }
        @JavascriptInterface public void setWallpaper() {
            runOnUiThread(new Runnable() { @Override public void run() { choose(); } });
        }
    }
    private void choose() {
        try {
            startActivity(new Intent(WallpaperManager.ACTION_CHANGE_LIVE_WALLPAPER)
                .putExtra(WallpaperManager.EXTRA_LIVE_WALLPAPER_COMPONENT, new ComponentName(this, Wall.class)));
        } catch (RuntimeException e) {
            try { startActivity(new Intent(WallpaperManager.ACTION_LIVE_WALLPAPER_CHOOSER)); }
            catch (RuntimeException e2) { Toast.makeText(this, "Máy này không hỗ trợ hình nền động", Toast.LENGTH_LONG).show(); }
        }
    }
    @Override public void onWindowFocusChanged(boolean f) {
        super.onWindowFocusChanged(f);
        if (f) getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY | View.SYSTEM_UI_FLAG_FULLSCREEN
            | View.SYSTEM_UI_FLAG_HIDE_NAVIGATION | View.SYSTEM_UI_FLAG_LAYOUT_STABLE | View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN | View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION);
    }
    @Override protected void onResume() { super.onResume(); web.onResume(); Page.js(web, "host.pause(0)"); }
    @Override protected void onPause() { Page.js(web, "host.pause(1)"); web.onPause(); super.onPause(); }
    @Override protected void onDestroy() { ((FrameLayout) web.getParent()).removeView(web); web.destroy(); super.onDestroy(); }
}
