// Android apps for Windows 10 Mobile. © Eliel 2026
using System;
using System.Collections.Generic;

namespace Droid
{
    /// <summary>
    /// What the Android side needs from the phone. The UWP app implements it over XAML; the tests implement it in memory.
    /// Everything here runs on one thread, the UI thread.
    /// </summary>
    public interface IHost
    {
        /// <summary>The activity on top changed (new, or back to an older one), or its title or content did.</summary>
        void Show(Activity top);
        /// <summary>The last activity finished.</summary>
        void Exit();
        void Toast(string text);
        void Dialog(DialogModel dialog);
        /// <summary>Runs work later on the UI thread; the returned action cancels it.</summary>
        Action Post(Action work, long delayMs);
        void OpenUrl(string url);
        /// <summary>A file of the APK ("res/drawable/x.png", "assets/y"), or null.</summary>
        byte[] ApkFile(string path);
        /// <summary>The app's private files, by name ("prefs/demo.txt", "files/a.dat"); null when missing.</summary>
        byte[] Load(string name);
        void Save(string name, byte[] data);
        double Width { get; }           // the screen, in dp
        double Height { get; }
        string Language { get; }        // two letters
    }

    /// <summary>A screen of the app, as the host draws it.</summary>
    public sealed class Activity
    {
        public Obj Java;                // the app's object
        public string Title = "";
        public View Content;            // null until setContentView
        public Obj Intent;
        public readonly List<MenuEntry> Menu = new List<MenuEntry>();
        public int Request = -1, Result; public Obj ResultData;     // startActivityForResult
        public bool Finished;
    }

    public sealed class MenuEntry { public int Id; public string Title = ""; public bool Enabled = true; }

    public sealed class DialogModel
    {
        public string Title = "", Message = "", Yes, No, Neutral;       // null: no such button
        public List<string> Items; public View Content; public bool Cancelable = true;
        /// <summary>-1 yes, -2 no, -3 neutral, 0 and up: an item; the host calls it once.</summary>
        public Action<int> Chosen;
        public Action Cancelled;
        public Action Close;            // set by the host: takes the dialog away without choosing
    }

    /// <summary>
    /// A View, without any Windows type. Kind is the closest known Android class ("Button", "LinearLayout", "ListView"...).
    /// The Java side changes it and calls Touch; the host listens to Changed and redraws what the name says.
    /// Lengths are dp: -1 match_parent, -2 wrap_content.
    /// </summary>
    public sealed class View
    {
        public string Kind = "View";
        public Obj Java;
        public View Parent;
        public readonly List<View> Kids = new List<View>();
        public int Id;

        public double Width = -2, Height = -2, Weight;
        public double[] Margin = new double[4], Padding = new double[4];       // left, top, right, bottom
        public int Gravity, LayoutGravity;      // Android's bits: 1 center_h, 3 left, 5 right, 16 center_v, 48 top, 80 bottom
        public double MinWidth, MinHeight;
        /// <summary>RelativeLayout's rules: the verb's name ("layout_below", "layout_centerInParent"...) to a view id, or -1 for true.</summary>
        public Dictionary<string, int> Rules;

        public bool Vertical;                   // LinearLayout and RadioGroup
        public int Visibility;                  // 0 visible, 4 invisible, 8 gone
        public bool Enabled = true, Clickable;
        public double Alpha = 1;

        public string Text = "", Hint = "";
        public double TextSize = 14; public uint? TextColor, Background;      // ARGB; null: the theme's
        public bool Bold, Italic, SingleLine; public int MaxLines, InputType;
        public byte[] Image; public string ScaleType = "fitCenter"; public byte[] BackgroundImage;
        public bool Checked; public int Max = 100, Progress; public bool Indeterminate = true;
        public int Columns = 1;                 // GridView

        public object Adapter;                  // ListView, GridView, Spinner: set by the Java side
        public Func<int> Count; public Func<int, View> Row;     // rows come from the adapter when the host asks
        public int Selected = -1;

        /// <summary>For apps that draw (Canvas): the host asks for a new picture of w x h when "draw" is touched.</summary>
        public Func<double, double, List<DrawOp>> Draw;

        // the host reports what the user did
        public Action Click; public Func<bool> LongClick;
        public Action<string> Typed; public Action<bool> CheckedByUser; public Action<int> Slid;
        public Action<int> ItemClick; public Func<int, bool> ItemLongClick; public Action<int> ItemSelected;
        /// <summary>action 0 down, 1 up, 2 move; position in dp; true: the app wants more of them.</summary>
        public Func<int, double, double, bool> Pointer;

        /// <summary>"text", "layout", "kids", "style", "visibility", "enabled", "checked", "progress", "image", "rows", "selected", "draw", "scroll", "focus".</summary>
        public event Action<View, string> Changed;
        public void Touch(string what) { var c = Changed; if (c != null) c(this, what); }
    }

    /// <summary>One Canvas call, already in dp and with the matrix applied. Kind: "rect", "oval", "round", "line", "path", "text", "image", "clear".</summary>
    public sealed class DrawOp
    {
        public string Kind;
        public double X, Y, W, H, Radius, Stroke, Size, Angle;      // Stroke 0: filled. Line: from X,Y to W,H. Text: Y is the baseline
        public uint Color; public string Text; public int Align;    // 0 left, 1 center, 2 right
        public double[] Points;                                     // path: pairs, NaN,NaN starts a new figure
        public byte[] Image; public object ImageKey;                // the same key means the same picture
        public double[] Source;                                     // part of the image, in its pixels: x, y, w, h
    }
}
