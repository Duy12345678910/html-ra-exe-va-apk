package app.clawd.lake;

import android.content.Context;
import android.webkit.WebSettings;
import android.webkit.WebView;

/** WebView đã cấu hình sẵn, chỉ nạp trang nằm trong app. */
final class Page {
    static WebView make(Context c, String hash, Object app) {
        WebView w = new WebView(c);
        WebSettings s = w.getSettings();
        s.setJavaScriptEnabled(true);
        s.setDomStorageEnabled(true);
        s.setMediaPlaybackRequiresUserGesture(false);
        s.setTextZoom(100);
        w.setBackgroundColor(0xff0d1428);
        w.setOverScrollMode(WebView.OVER_SCROLL_NEVER);
        w.setVerticalScrollBarEnabled(false);
        if (app != null) w.addJavascriptInterface(app, "App");
        w.loadUrl("file:///android_asset/index.html" + hash);
        return w;
    }
    static void js(WebView w, String code) {
        if (w != null) w.evaluateJavascript("window.host&&(" + code + ")", null);
    }
}
