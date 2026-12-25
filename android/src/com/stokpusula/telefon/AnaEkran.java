package com.stokpusula.telefon;

import android.app.Activity;
import android.app.AlertDialog;
import android.app.DownloadManager;
import android.content.ActivityNotFoundException;
import android.content.DialogInterface;
import android.content.Intent;
import android.graphics.Color;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.os.Environment;
import android.text.InputType;
import android.view.Gravity;
import android.view.View;
import android.view.inputmethod.InputMethodManager;
import android.webkit.CookieManager;
import android.webkit.DownloadListener;
import android.webkit.URLUtil;
import android.webkit.ValueCallback;
import android.webkit.WebChromeClient;
import android.webkit.WebResourceError;
import android.webkit.WebResourceRequest;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.Button;
import android.widget.EditText;
import android.widget.FrameLayout;
import android.widget.LinearLayout;
import android.widget.TextView;
import android.widget.Toast;

/** StokPusula'yı bilgisayardan (aynı Wi-Fi) ya da internet adresinden açan telefon uygulaması. */
public class AnaEkran extends Activity {
    private static final int DOSYA = 1;
    private WebView sayfa;
    private LinearLayout baglan;
    private EditText adresKutusu;
    private TextView hata;
    private ValueCallback<Uri[]> dosyaBekleyen;
    private boolean acilamadi;

    @Override protected void onCreate(Bundle durum) {
        super.onCreate(durum);
        FrameLayout kok = new FrameLayout(this);
        kok.setFitsSystemWindows(true);
        sayfa = new WebView(this);
        kok.addView(sayfa);
        baglan = baglanEkrani();
        kok.addView(baglan);
        setContentView(kok);
        sayfaAyarla();

        String kayitli = getPreferences(MODE_PRIVATE).getString("adres", "");
        adresKutusu.setText(kayitli);
        if (durum != null && sayfa.restoreState(durum) != null) goster(false);
        else if (kayitli.isEmpty()) goster(true);
        else ac(kayitli);
    }

    private int dp(int x) { return Math.round(x * getResources().getDisplayMetrics().density); }

    private LinearLayout baglanEkrani() {
        LinearLayout l = new LinearLayout(this);
        l.setOrientation(LinearLayout.VERTICAL);
        l.setGravity(Gravity.CENTER_VERTICAL);
        l.setPadding(dp(28), dp(28), dp(28), dp(28));
        l.setBackgroundColor(Color.WHITE);
        l.setClickable(true);

        TextView baslik = new TextView(this);
        baslik.setText("StokPusula'ya bağlan");
        baslik.setTextSize(26);
        baslik.setTextColor(Color.rgb(21, 48, 42));
        l.addView(baslik);

        TextView anlat = new TextView(this);
        anlat.setText("Bilgisayarda BASLAT_TELEFON dosyasını aç. Siyah pencerede yazan adresi buraya gir. Telefon ve bilgisayar aynı Wi-Fi ağında olmalı.");
        anlat.setTextSize(16);
        anlat.setPadding(0, dp(12), 0, dp(20));
        l.addView(anlat);

        adresKutusu = new EditText(this);
        adresKutusu.setHint("192.168.1.25");
        adresKutusu.setSingleLine(true);
        adresKutusu.setInputType(InputType.TYPE_CLASS_TEXT | InputType.TYPE_TEXT_VARIATION_URI);
        l.addView(adresKutusu);

        hata = new TextView(this);
        hata.setTextColor(Color.rgb(163, 38, 28));
        hata.setTextSize(15);
        hata.setPadding(0, dp(8), 0, dp(8));
        l.addView(hata);

        Button b = new Button(this);
        b.setText("Bağlan");
        b.setAllCaps(false);
        b.setTextSize(17);
        b.setOnClickListener(new View.OnClickListener() {
            @Override public void onClick(View v) {
                String adres = Adres.duzelt(adresKutusu.getText().toString());
                if (adres == null) { hata.setText("Adresi kontrol et. Örnek: 192.168.1.25"); return; }
                adresKutusu.setText(adres);
                getPreferences(MODE_PRIVATE).edit().putString("adres", adres).apply();
                ((InputMethodManager) getSystemService(INPUT_METHOD_SERVICE)).hideSoftInputFromWindow(v.getWindowToken(), 0);
                hata.setText("Bağlanılıyor…");
                ac(adres);
            }
        });
        l.addView(b);
        return l;
    }

    private void goster(boolean baglanGorunsun) {
        baglan.setVisibility(baglanGorunsun ? View.VISIBLE : View.GONE);
    }

    private void ac(String adres) {
        acilamadi = false;
        sayfa.loadUrl(adres);
    }

    private String sunucu() {
        Uri u = Uri.parse(getPreferences(MODE_PRIVATE).getString("adres", ""));
        return u.getEncodedAuthority();
    }

    private void sayfaAyarla() {
        WebSettings a = sayfa.getSettings();
        a.setJavaScriptEnabled(true);
        a.setDomStorageEnabled(true);
        a.setAllowFileAccess(false);
        a.setAllowContentAccess(true);   // seçilen Excel dosyasını okuyabilmek için
        CookieManager.getInstance().setAcceptCookie(true);

        sayfa.setWebViewClient(new WebViewClient() {
            // Android 7 ve üstünde çağrılır. Derleme API 23 ile yapıldığı için @Override yazılamıyor.
            public boolean shouldOverrideUrlLoading(WebView w, WebResourceRequest istek) {
                Uri u = istek.getUrl();
                if (u.getEncodedAuthority() != null && u.getEncodedAuthority().equals(sunucu())) return false;
                try { startActivity(new Intent(Intent.ACTION_VIEW, u)); } catch (ActivityNotFoundException e) { /* açacak uygulama yok */ }
                return true;   // başka siteler uygulamanın içinde açılmaz
            }
            @Override public void onReceivedError(WebView w, WebResourceRequest istek, WebResourceError h) {
                if (!istek.isForMainFrame()) return;
                acilamadi = true;
                hata.setText("Bağlanılamadı. Bilgisayarda program açık mı, ikisi aynı Wi-Fi'da mı, güvenlik duvarı izin verdi mi?");
                goster(true);
            }
            @Override public void onPageFinished(WebView w, String url) {
                if (acilamadi) return;
                hata.setText("");
                goster(false);
                CookieManager.getInstance().flush();   // giriş bilgisi uygulama kapanınca kaybolmasın
            }
        });

        sayfa.setWebChromeClient(new WebChromeClient() {
            @Override public boolean onShowFileChooser(WebView w, ValueCallback<Uri[]> geri, FileChooserParams p) {
                if (dosyaBekleyen != null) dosyaBekleyen.onReceiveValue(null);
                dosyaBekleyen = geri;
                Intent i = new Intent(Intent.ACTION_GET_CONTENT);
                i.addCategory(Intent.CATEGORY_OPENABLE);
                i.setType("*/*");
                try { startActivityForResult(i, DOSYA); }
                catch (ActivityNotFoundException e) { dosyaBekleyen = null; return false; }
                return true;
            }
        });

        sayfa.setDownloadListener(new DownloadListener() {
            @Override public void onDownloadStart(String url, String ajan, String icerik, String tur, long boy) {
                String ad = URLUtil.guessFileName(url, icerik, tur);
                DownloadManager.Request r = new DownloadManager.Request(Uri.parse(url));
                r.addRequestHeader("Cookie", CookieManager.getInstance().getCookie(url));
                r.setMimeType(tur);
                r.setTitle(ad);
                r.setNotificationVisibility(DownloadManager.Request.VISIBILITY_VISIBLE_NOTIFY_COMPLETED);
                if (Build.VERSION.SDK_INT >= 29) r.setDestinationInExternalPublicDir(Environment.DIRECTORY_DOWNLOADS, ad);
                else r.setDestinationInExternalFilesDir(AnaEkran.this, Environment.DIRECTORY_DOWNLOADS, ad);
                ((DownloadManager) getSystemService(DOWNLOAD_SERVICE)).enqueue(r);
                Toast.makeText(AnaEkran.this, ad + " indiriliyor", Toast.LENGTH_LONG).show();
            }
        });
    }

    @Override protected void onActivityResult(int kod, int sonuc, Intent veri) {
        super.onActivityResult(kod, sonuc, veri);
        if (kod != DOSYA || dosyaBekleyen == null) return;
        Uri u = sonuc == RESULT_OK && veri != null ? veri.getData() : null;
        dosyaBekleyen.onReceiveValue(u == null ? null : new Uri[] { u });
        dosyaBekleyen = null;
    }

    @Override public void onBackPressed() {
        if (baglan.getVisibility() == View.VISIBLE) { super.onBackPressed(); return; }
        if (sayfa.canGoBack()) { sayfa.goBack(); return; }
        new AlertDialog.Builder(this).setMessage("StokPusula'dan çıkılsın mı?")
            .setPositiveButton("Çık", new DialogInterface.OnClickListener() { @Override public void onClick(DialogInterface d, int i) { finish(); } })
            .setNegativeButton("Vazgeç", null)
            .setNeutralButton("Adresi değiştir", new DialogInterface.OnClickListener() { @Override public void onClick(DialogInterface d, int i) { hata.setText(""); goster(true); } })
            .show();
    }

    @Override protected void onSaveInstanceState(Bundle d) { super.onSaveInstanceState(d); sayfa.saveState(d); }
}
