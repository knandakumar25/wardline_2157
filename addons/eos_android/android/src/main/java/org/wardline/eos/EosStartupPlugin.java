package org.wardline.eos;

import android.app.Activity;
import android.view.View;

import com.epicgames.mobile.eossdk.EOSSDK;

import org.godotengine.godot.Godot;
import org.godotengine.godot.plugin.GodotPlugin;

/**
 * Starts Epic's EOS SDK on Android: loads its native library and hands it the activity, which must
 * happen before the game's C# code initializes the platform. It adds no methods for the game to call.
 */
public class EosStartupPlugin extends GodotPlugin {
    static {
        System.loadLibrary("EOSSDK");
    }

    /** Called by Godot, which finds this class through the manifest. */
    public EosStartupPlugin(Godot godot) {
        super(godot);
    }

    /** The name in the manifest entry. */
    @Override
    public String getPluginName() {
        return "EosStartup";
    }

    /** Passes the activity to the SDK; no view is added. */
    @Override
    public View onMainCreate(Activity activity) {
        EOSSDK.init(activity);
        return null;
    }
}
