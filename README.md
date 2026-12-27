# html-ra-exe-va-apk

Hình nền động pixel "Hồ nước của Clawd": trời theo giờ thực, thời tiết từ Open-Meteo, hiệu ứng khi di và bấm chuột, âm thanh tổng hợp tại chỗ. Toàn bộ cảnh nằm trong `index.html`, mở bằng trình duyệt là chạy.

| Bản | Nguồn | Tình trạng |
|---|---|---|
| HTML | `index.html` | Đã chạy thử bằng Chromium |
| Lively Wallpaper | `LivelyInfo.json`, `LivelyProperties.json`, `thumbnail.jpg` | Chưa thử trong Lively |
| Android (APK) | `android/` | Build và ký được, chưa thử trên máy thật |
| Windows (EXE) | `windows/` | Đã thử khởi động và gắn vào desktop bằng Wine, chưa thử trên Windows thật |

## Tải về

- [Windows 10/11 64-bit (EXE)](https://github.com/Duy12345678910/html-ra-exe-va-apk/raw/main/download/Clawd_Wallpaper.exe)
- [Android 6 trở lên (APK)](https://github.com/Duy12345678910/html-ra-exe-va-apk/raw/main/download/Clawd_Wallpaper.apk)
- [Lively Wallpaper (ZIP)](https://github.com/Duy12345678910/html-ra-exe-va-apk/raw/main/download/Clawd_Wallpaper_Lively.zip)

## Build

Lively: nén `index.html`, `LivelyInfo.json`, `LivelyProperties.json`, `thumbnail.jpg` thành một file zip rồi kéo vào Lively.

Android (Ubuntu: `aapt zipalign apksigner dalvik-exchange android-sdk-platform-23` và JDK 17 trở lên; `API34` là jar `org.robolectric:android-all:14-robolectric-10818077` từ Maven Central):

    KS_PASS=... OUT=/tmp/apk API34=/duong/dan/android-all.jar android/build.sh

Khoá ký được tạo ở `$OUT/key.jks`, không lưu trong repo. Hãy giữ lại khoá này: bản cập nhật ký bằng khoá khác sẽ không cài đè được.

Windows (.NET SDK 8, máy chạy cần WebView2 Runtime):

    dotnet build windows -c Release

Lần mở đầu tiên, bản Windows tự chép mình vào `%LOCALAPPDATA%\ClawdLake` và bật chạy cùng Windows (`HKCU\...\Run`). Tắt bằng menu của biểu tượng cạnh đồng hồ.
