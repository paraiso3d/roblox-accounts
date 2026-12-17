package com.paraiso3d.phoneview;

/** Runs on a PC: java com.paraiso3d.phoneview.Check [port of a running phone view on 127.0.0.1] */
public class Check {
    static int fails;
    static void is(String what, Object got, Object want) { boolean ok = want == null ? got == null : want.equals(got); if (!ok) fails++; System.out.println((ok ? "PASS  " : "FAIL  ") + what + (ok ? "" : ": " + got)); }
    public static void main(String[] a) {
        is("plain address", Address.clean("192.168.1.5"), "http://192.168.1.5:8765"); is("as shown on the PC", Address.clean("http://192.168.1.5:8766"), "http://192.168.1.5:8766"); is("spaces, commas, slash", Address.clean(" 192,168,1,5 : 8765/ "), "http://192.168.1.5:8765");
        is("Tailscale", Address.clean("100.101.2.3:8765"), "http://100.101.2.3:8765"); is("10.x", Address.clean("10.0.0.7"), "http://10.0.0.7:8765"); is("172.16-31", Address.clean("172.31.0.1"), "http://172.31.0.1:8765");
        for (String bad : new String[] {null, "", "roblox.com", "https://192.168.1.5", "8.8.8.8", "172.32.0.1", "100.128.0.1", "127.0.0.1", "192.168.1.256", "192.168.1.5:0", "192.168.1.5:99999", "192.168.1.5/evil", "192.168.1.5@8.8.8.8", "file:///etc/hosts", "javascript:alert(1)"}) is("refused: " + bad, Address.clean(bad), null);
        String s = "http://192.168.1.5:8765"; is("same site", Address.sameSite(s, s + "/big/1"), true); is("longer port is another site", Address.sameSite(s, s + "0/"), false); is("trick address is another site", Address.sameSite(s, s + "@evil.example/"), false); is("other site", Address.sameSite(s, "https://roblox.com/"), false);
        if (a.length > 0) { byte[] me = {127, 0, 0, 1}; int port = Integer.parseInt(a[0]); long t = System.nanoTime(); java.util.List<String> f = Finder.find(me, port); System.out.println("      search took " + (System.nanoTime() - t) / 1000000 + " ms"); is("finds phone view", f.contains("http://127.0.0.1:" + port), true); is("not on another port", Finder.answers(me, 9), false); }
        System.out.println("Failures: " + fails); System.exit(fails == 0 ? 0 : 1);
    }
}
