package com.stokpusula.telefon;

import java.net.URI;
import java.net.URISyntaxException;

/** "192.168.1.25" → "http://192.168.1.25:5175", "stokpusula.com" → "https://stokpusula.com" */
final class Adres {
    static final int KAPI = 5175;
    private Adres() { }

    static String duzelt(String x) {
        x = x.trim().replace(" ", "");
        if (x.isEmpty()) return null;
        boolean yerel = x.replaceFirst("^https?://", "").matches("[0-9.]+(:[0-9]+)?(/.*)?");
        if (!x.contains("://")) x = (yerel ? "http://" : "https://") + x;
        try {
            URI u = new URI(x);
            if (u.getHost() == null || !("http".equals(u.getScheme()) || "https".equals(u.getScheme()))) return null;
            if (yerel && !u.getHost().matches("([0-9]{1,3}\\.){3}[0-9]{1,3}")) return null;
            int kapi = u.getPort() == -1 && yerel && "http".equals(u.getScheme()) ? KAPI : u.getPort();
            return u.getScheme() + "://" + u.getHost() + (kapi == -1 ? "" : ":" + kapi);
        } catch (URISyntaxException e) { return null; }
    }
}
