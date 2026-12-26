package app.clawd.lake;

import android.app.Presentation;
import android.content.Context;
import android.hardware.display.DisplayManager;
import android.hardware.display.VirtualDisplay;
import android.os.Handler;
import android.os.Looper;
import android.service.wallpaper.WallpaperService;
import android.util.Log;
import android.view.MotionEvent;
import android.view.SurfaceHolder;
import android.webkit.RenderProcessGoneDetail;
import android.webkit.WebView;
import android.webkit.WebViewClient;

/**
 * Hình nền động. WebView không vẽ thẳng lên Surface của hình nền được, nên tạo một màn hình ảo
 * có đích là Surface đó rồi hiện WebView trên màn hình ảo. Màn hình ảo này là riêng của app, không cần quyền.
 */
public class Wall extends WallpaperService {
    @Override public Engine onCreateEngine() { return new Scene(); }

    private class Scene extends Engine {
        private final Handler ui = new Handler(Looper.getMainLooper());
        private VirtualDisplay display;
        private Presentation screen;
        private WebView web;
        private int w, h, tries;
        private long lastMove;

        @Override public void onCreate(SurfaceHolder sh) { super.onCreate(sh); setTouchEventsEnabled(true); }

        @Override public void onSurfaceChanged(SurfaceHolder sh, int f, int nw, int nh) {
            super.onSurfaceChanged(sh, f, nw, nh);
            close(); // đích vẽ hoặc kích thước đã đổi: dựng lại
            w = nw; h = nh; tries = 0;
            open();
        }
        private void open() {
            if (w <= 0 || h <= 0 || !getSurfaceHolder().getSurface().isValid()) return;
            try {
                DisplayManager dm = (DisplayManager) getSystemService(Context.DISPLAY_SERVICE);
                display = dm.createVirtualDisplay("clawd-lake", w, h, getResources().getDisplayMetrics().densityDpi,
                    getSurfaceHolder().getSurface(), DisplayManager.VIRTUAL_DISPLAY_FLAG_OWN_CONTENT_ONLY);
                screen = new Presentation(Wall.this, display.getDisplay(), R.style.Full);
                web = Page.make(screen.getContext(), "#wall", null);
                web.setWebViewClient(new WebViewClient() {
                    @Override public void onPageFinished(WebView v, String u) { apply(); }
                    @Override public boolean onRenderProcessGone(WebView v, RenderProcessGoneDetail d) {
                        if (v == web) { close(); retry(); }
                        return true;
                    }
                });
                screen.setContentView(web);
                screen.show();
            } catch (RuntimeException e) {
                Log.e("ClawdLake", "Không dựng được hình nền", e);
                close(); retry();
            }
        }
        private void retry() {
            if (tries++ < 4) ui.postDelayed(new Runnable() { @Override public void run() { if (web == null) open(); } }, 1500L * tries);
        }
        /** Đồng bộ: chạy khi đang thấy, dừng hẳn khi bị che hoặc tắt màn hình. */
        private void apply() {
            if (web == null) return;
            if (isVisible()) {
                web.onResume();
                boolean on = getSharedPreferences("wall", MODE_PRIVATE).getBoolean("sound", false);
                Page.js(web, "host.reload(),host.mute(" + !on + "),host.pause(0)");
            } else {
                Page.js(web, "host.pause(1)");
                web.onPause();
            }
        }
        @Override public void onVisibilityChanged(boolean v) { super.onVisibilityChanged(v); apply(); }

        @Override public void onTouchEvent(MotionEvent e) {
            super.onTouchEvent(e);
            int a = e.getActionMasked();
            if (web == null || w <= 0) return;
            String at = "(" + e.getX() / w + "," + e.getY() / h + ")";
            if (a == MotionEvent.ACTION_DOWN) Page.js(web, "host.click" + at);
            else if (a == MotionEvent.ACTION_MOVE && e.getEventTime() - lastMove > 40) { lastMove = e.getEventTime(); Page.js(web, "host.move" + at); }
        }
        private void close() {
            WebView old = web; web = null;
            if (screen != null) { try { screen.dismiss(); } catch (RuntimeException ignored) { } screen = null; }
            if (old != null) { if (old.getParent() != null) ((android.view.ViewGroup) old.getParent()).removeView(old); old.destroy(); }
            if (display != null) { display.release(); display = null; }
        }
        @Override public void onSurfaceDestroyed(SurfaceHolder sh) { w = h = 0; close(); super.onSurfaceDestroyed(sh); }
        @Override public void onDestroy() { ui.removeCallbacksAndMessages(null); close(); super.onDestroy(); }
    }
}
