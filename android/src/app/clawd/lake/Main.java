package app.clawd.lake;

import android.app.Activity;
import android.app.WallpaperManager;
import android.content.ComponentName;
import android.content.Intent;
import android.content.SharedPreferences;
import android.graphics.drawable.GradientDrawable;
import android.os.Bundle;
import android.view.Gravity;
import android.view.View;
import android.view.WindowManager;
import android.webkit.RenderProcessGoneDetail;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.Button;
import android.widget.FrameLayout;
import android.widget.LinearLayout;
import android.widget.Toast;

/** Xem cảnh toàn màn hình, chỉnh cài đặt, đặt làm hình nền. */
public class Main extends Activity implements View.OnClickListener {
    private WebView web;
    private Button set, sound;
    private SharedPreferences prefs;

    @Override protected void onCreate(Bundle b) {
        super.onCreate(b);
        prefs = getSharedPreferences("wall", MODE_PRIVATE);
        FrameLayout root = new FrameLayout(this);
        web = Page.make(this, "");
        web.setWebViewClient(new WebViewClient() {
            @Override public boolean onRenderProcessGone(WebView v, RenderProcessGoneDetail d) { recreate(); return true; }
        });
        root.addView(web, new FrameLayout.LayoutParams(-1, -1));
        LinearLayout bar = new LinearLayout(this);
        set = button("Đặt làm hình nền", 0xffb4603f);
        sound = button("", 0xff2a2735);
        LinearLayout.LayoutParams a = new LinearLayout.LayoutParams(0, dp(52), 1), c = new LinearLayout.LayoutParams(0, dp(52), 1);
        a.rightMargin = dp(10);
        bar.addView(set, a);
        bar.addView(sound, c);
        FrameLayout.LayoutParams p = new FrameLayout.LayoutParams(-1, -2, Gravity.BOTTOM);
        p.setMargins(dp(16), 0, dp(16), dp(28));
        root.addView(bar, p);
        setContentView(root);
        label();
    }
    private int dp(int v) { return Math.round(v * getResources().getDisplayMetrics().density); }
    private Button button(String t, int color) {
        Button b = new Button(this);
        GradientDrawable g = new GradientDrawable();
        g.setColor(color);
        g.setStroke(dp(3), 0xff100f18);
        b.setBackground(g);
        b.setText(t);
        b.setAllCaps(false);
        b.setTextSize(15);
        b.setTextColor(0xfff2e6d8);
        b.setPadding(dp(6), 0, dp(6), 0);
        b.setOnClickListener(this);
        return b;
    }
    private void label() { sound.setText(prefs.getBoolean("sound", false) ? "Tiếng hình nền: bật" : "Tiếng hình nền: tắt"); }

    @Override public void onClick(View v) {
        if (v == sound) {
            prefs.edit().putBoolean("sound", !prefs.getBoolean("sound", false)).apply();
            label();
            return;
        }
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
