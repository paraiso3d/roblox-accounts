package com.paraiso3d.phoneview;

import java.util.regex.Matcher;
import java.util.regex.Pattern;

/** Turns what the user typed into http://number:port, and only for private networks. */
final class Address {
    static final int PORT = 8765;
    private static final Pattern FORM = Pattern.compile("(?:http://)?(\\d{1,3})\\.(\\d{1,3})\\.(\\d{1,3})\\.(\\d{1,3})(?::(\\d{1,5}))?/?", Pattern.CASE_INSENSITIVE);

    private Address() { }

    /** Returns null if it isn't an address this app may open. */
    static String clean(String typed) {
        Matcher m = FORM.matcher(typed == null ? "" : typed.replace(" ", "").replace(',', '.'));
        if (!m.matches()) return null;
        int[] b = new int[4];
        for (int i = 0; i < 4; i++) { b[i] = Integer.parseInt(m.group(i + 1)); if (b[i] > 255) return null; }
        int port = m.group(5) == null ? PORT : Integer.parseInt(m.group(5));
        if (port < 1 || port > 65535 || !isPrivate(b[0], b[1])) return null;
        return "http://" + b[0] + "." + b[1] + "." + b[2] + "." + b[3] + ":" + port;
    }

    /** Home networks, and 100.64-127 which Tailscale uses. */
    static boolean isPrivate(int a, int b) {
        return a == 10 || (a == 192 && b == 168) || (a == 172 && b >= 16 && b <= 31) || (a == 100 && b >= 64 && b <= 127);
    }

    static boolean sameSite(String site, String url) { return site != null && url != null && (url.equals(site) || url.startsWith(site + "/")); }
}
