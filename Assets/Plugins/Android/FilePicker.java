package app.hanamori.picker;

import android.app.Activity;
import android.app.Fragment;
import android.content.Intent;
import android.net.Uri;
import android.os.Bundle;

import com.unity3d.player.UnityPlayer;

import java.io.File;
import java.io.FileOutputStream;
import java.io.InputStream;
import java.io.OutputStream;

/** Lets the player pick one file and copies it to a place the game can read. */
@SuppressWarnings("deprecation")
public class FilePicker extends Fragment {
    private static final int REQUEST = 4711;
    private static final String TAG = "hanamori-file-picker";
    private String object, method, target;

    public static void open(final Activity activity, final String object, final String method, final String target) {
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                FilePicker picker = new FilePicker();
                picker.object = object;
                picker.method = method;
                picker.target = target;
                activity.getFragmentManager().beginTransaction().add(picker, TAG).commitAllowingStateLoss();
            }
        });
    }

    @Override
    public void onCreate(Bundle state) {
        super.onCreate(state);
        setRetainInstance(true);
        if (target == null) { // Android restarted the game while the picker was open
            close();
            return;
        }
        Intent intent = new Intent(Intent.ACTION_OPEN_DOCUMENT);
        intent.addCategory(Intent.CATEGORY_OPENABLE);
        intent.setType("*/*");
        try {
            startActivityForResult(intent, REQUEST);
        } catch (RuntimeException e) {
            answer("error");
            close();
        }
    }

    @Override
    public void onActivityResult(int request, int result, Intent data) {
        if (request != REQUEST) return;
        final Uri uri = result == Activity.RESULT_OK && data != null ? data.getData() : null;
        if (uri == null) {
            answer("cancel");
            close();
            return;
        }
        final android.content.ContentResolver files = getActivity().getContentResolver();
        new Thread(new Runnable() {
            @Override
            public void run() {
                try (InputStream in = files.openInputStream(uri); OutputStream out = new FileOutputStream(new File(target))) {
                    byte[] part = new byte[65536];
                    int n;
                    while ((n = in.read(part)) > 0) out.write(part, 0, n);
                } catch (Exception e) {
                    answer("error");
                    return;
                }
                answer("ok");
            }
        }).start();
        close();
    }

    private void answer(String text) {
        if (object != null) UnityPlayer.UnitySendMessage(object, method, text);
    }

    private void close() {
        if (getFragmentManager() != null) getFragmentManager().beginTransaction().remove(this).commitAllowingStateLoss();
    }
}
