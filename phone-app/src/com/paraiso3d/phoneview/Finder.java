package com.paraiso3d.phoneview;

import java.io.IOException;
import java.io.InputStream;
import java.net.Inet4Address;
import java.net.InetAddress;
import java.net.InetSocketAddress;
import java.net.NetworkInterface;
import java.net.Socket;
import java.util.ArrayList;
import java.util.Collections;
import java.util.List;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;

/** Looks for phone view on the phone's own Wi-Fi. Runs only when the user taps "Find my PC". */
final class Finder {
    private Finder() { }

    /** The phone's Wi-Fi address, or null. Mobile data is left out on purpose: that is the phone company's network. */
    static byte[] wifi() {
        try {
            for (NetworkInterface n : Collections.list(NetworkInterface.getNetworkInterfaces())) {
                String name = n.getName();
                if (!n.isUp() || !(name.startsWith("wlan") || name.startsWith("swlan") || name.startsWith("ap") || name.startsWith("eth"))) continue;
                for (InetAddress a : Collections.list(n.getInetAddresses())) {
                    byte[] b = a.getAddress();
                    if (a instanceof Inet4Address && Address.isPrivate(b[0] & 255, b[1] & 255)) return b;
                }
            }
        } catch (IOException e) { return null; }
        return null;
    }

    /** Asks every address near the phone (same first three numbers) whether phone view answers there. */
    static List<String> find(final byte[] me, final int port) {
        final List<String> found = Collections.synchronizedList(new ArrayList<String>());
        ExecutorService pool = Executors.newFixedThreadPool(48);
        for (int i = 1; i < 255; i++) {
            final byte[] b = {me[0], me[1], me[2], (byte) i};
            pool.execute(() -> { if (answers(b, port)) found.add("http://" + (b[0] & 255) + "." + (b[1] & 255) + "." + (b[2] & 255) + "." + (b[3] & 255) + ":" + port); });
        }
        pool.shutdown();
        try { pool.awaitTermination(15, TimeUnit.SECONDS); } catch (InterruptedException e) { Thread.currentThread().interrupt(); }
        pool.shutdownNow();
        synchronized (found) { List<String> r = new ArrayList<>(found); Collections.sort(r); return r; }
    }

    static boolean answers(byte[] ip, int port) {
        try (Socket s = new Socket()) {
            InetAddress a = InetAddress.getByAddress(ip);
            s.connect(new InetSocketAddress(a, port), 900); s.setSoTimeout(2000);
            s.getOutputStream().write(("GET / HTTP/1.1\r\nHost: " + a.getHostAddress() + ":" + port + "\r\nConnection: close\r\n\r\n").getBytes("US-ASCII"));
            InputStream in = s.getInputStream(); byte[] buf = new byte[4096]; int n = 0, got;
            while (n < buf.length && (got = in.read(buf, n, buf.length - n)) > 0) n += got;
            return new String(buf, 0, n, "UTF-8").contains("<title>Roblox Accounts</title>");
        } catch (IOException e) { return false; }
    }
}
