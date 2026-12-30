// Android apps for Windows 10 Mobile. © Eliel 2026
// Everything runs on the one UI thread: handlers, threads, timers and tasks are work posted to it.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Droid
{
    public sealed class Waiting { public object Key; public int What = int.MinValue; public Action Cancel; public bool Done; }
    public sealed class HandlerData { public Obj Callback; public List<Waiting> Queue = new List<Waiting>(); }
    public sealed class Msg { public int What, Arg1, Arg2; public object Value; public Obj Target; public Extras Data; }
    public sealed class Executor { public bool Shut; }

    /// <summary>A java.lang.Thread.</summary>
    public sealed class Worker { public object Task; public bool Started, Interrupted; public string Name = "thread"; }

    /// <summary>A Timer, CountDownTimer or AsyncTask.</summary>
    public sealed class Clockwork
    {
        public long Total, Interval, Left;
        public bool Cancelled, Finished;
        public int Run;                     // restarting makes older posts stale
        public object Result;
    }

    public sealed partial class Java
    {
        // the posted work of views, to take it back
        readonly List<Waiting> posted = new List<Waiting>();

        void Post(Action work, long delayMs, object key = null)
        {
            var w = new Waiting { Key = key };
            if (key != null) posted.Add(w);
            w.Cancel = App.Host.Post(() =>
            {
                if (w.Done) return;
                w.Done = true;
                posted.Remove(w);
                App.Event(() => vm.Enter(work));
            }, Math.Max(0, delayMs));
        }

        void Forget(object key)
        {
            foreach (var w in posted.Where(w => w.Key == key).ToArray()) { w.Done = true; if (w.Cancel != null) w.Cancel(); posted.Remove(w); }
        }

        public void RunTask(object task)
        {
            var o = task as Obj;
            if (o == null) return;
            var w = o.Peer as Worker;
            if (!vm.Call(o, "run()V") && w != null && w.Task != null) vm.Call(w.Task, "run()V");
        }

        object OfWorker(Obj o, Worker w, MethodRef f, Args a)
        {
            switch (f.Name)
            {
                case "start":
                    if (w.Started) throw vm.Error("java/lang/IllegalThreadStateException");
                    w.Started = true;
                    if (App != null) Post(() => RunTask(o), 0);
                    return null;
                case "run": if (w.Task != null) vm.Call(w.Task, "run()V"); return null;
                case "interrupt": w.Interrupted = true; return null;
                case "isInterrupted": return w.Interrupted;
                case "isAlive": return false;
                case "join": case "setDaemon": case "setPriority": case "quit": case "quitSafely": return null;
                case "setName": w.Name = a.S(0); return null;
                case "getName": return w.Name;
                case "getId": return 1L;
                case "getLooper": return Constant("android/os/Looper", "main", new Marker("looper"));
            }
            return NotHere;
        }

        object OfExecutor(Executor e, MethodRef f, Args a)
        {
            switch (f.Name)
            {
                case "execute": case "submit": case "post": { var task = a.Ob(0); Post(() => RunTask(task), 0); return f.Name == "submit" ? New("java/util/concurrent/Future", new Marker("future")) : null; }
                case "schedule": { var task = a.Ob(0); Post(() => RunTask(task), a.L(1)); return New("java/util/concurrent/Future", new Marker("future")); }
                case "shutdown": case "shutdownNow": e.Shut = true; return null;
                case "isShutdown": return e.Shut;
            }
            return NotHere;
        }

        // ---- Handler and Message ----

        void Send(Obj handler, HandlerData h, object task, Msg m, long delay)
        {
            var w = new Waiting { Key = task, What = m == null ? int.MinValue : m.What };
            h.Queue.Add(w);
            w.Cancel = App.Host.Post(() =>
            {
                if (w.Done) return;
                w.Done = true;
                h.Queue.Remove(w);
                App.Event(() => vm.Enter(() => { if (task != null) RunTask(task); else Deliver(handler, h, m); }));
            }, Math.Max(0, delay));
        }

        void Deliver(Obj handler, HandlerData h, Msg m)
        {
            var message = New("android/os/Message", m);
            if (h.Callback != null && vm.Call(h.Callback, "handleMessage(android/os/Message)Z", message) && vm.RP != 0) return;
            vm.Call(handler, "handleMessage(android/os/Message)V", message);
        }

        void Drop(HandlerData h, Func<Waiting, bool> which)
        {
            foreach (var w in h.Queue.Where(which).ToArray()) { w.Done = true; if (w.Cancel != null) w.Cancel(); h.Queue.Remove(w); }
        }

        object OfHandler(Obj o, HandlerData h, MethodRef f, Args a)
        {
            switch (f.Name)
            {
                case "post": case "postAtFrontOfQueue": Send(o, h, a.Ob(0), null, 0); return true;
                case "postDelayed": Send(o, h, a.Ob(0), null, a.L(1)); return true;
                case "postAtTime": Send(o, h, a.Ob(0), null, a.L(1) - Uptime()); return true;
                case "removeCallbacks": { var task = a.O[0]; Drop(h, w => w.Key == task); return null; }
                case "removeMessages": { int what = a.I(0); Drop(h, w => w.What == what); return null; }
                case "removeCallbacksAndMessages": Drop(h, w => true); return null;
                case "hasMessages": return h.Queue.Any(w => w.What == a.I(0));
                case "sendEmptyMessage": Send(o, h, null, new Msg { What = a.I(0), Target = o }, 0); return true;
                case "sendEmptyMessageDelayed": Send(o, h, null, new Msg { What = a.I(0), Target = o }, a.L(1)); return true;
                case "sendMessage": case "sendMessageDelayed": case "sendMessageAtFrontOfQueue": Send(o, h, null, a.Peer<Msg>(0), a.Count > 1 ? a.L(1) : 0); return true;
                case "obtainMessage":
                {
                    var m = new Msg { Target = o };
                    if (a.Count > 0) m.What = a.I(0);
                    if (a.Count == 2) m.Value = a.O[1];
                    if (a.Count >= 3) { m.Arg1 = a.I(1); m.Arg2 = a.I(2); }
                    if (a.Count == 4) m.Value = a.O[3];
                    return New("android/os/Message", m);
                }
                case "dispatchMessage": case "handleMessage": return null;
                case "getLooper": return Constant("android/os/Looper", "main", new Marker("looper"));
            }
            return NotHere;
        }

        object OfMessage(Obj o, Msg m, MethodRef f, Args a)
        {
            switch (f.Name)
            {
                case "sendToTarget": if (m.Target != null) Send(m.Target, (HandlerData)m.Target.Peer, null, m, 0); return null;
                case "setData": m.Data = a.Peer<Extras>(0); return null;
                case "getData": case "peekData": return New("android/os/Bundle", m.Data ?? (m.Data = new Extras()));
                case "recycle": return null;
            }
            return NotHere;
        }

        // ---- timers and AsyncTask ----

        object OfClockwork(Obj o, Clockwork c, MethodRef f, Args a)
        {
            if (vm.Is(o.C, "java/util/Timer"))
                switch (f.Name)
                {
                    case "schedule": case "scheduleAtFixedRate":
                    {
                        var task = a.Ob(0);
                        long delay = f.Shorty[2] == 'L' ? Millis((DateTime)a.Ob(1).Peer) - Millis(DateTime.Now) : a.L(1);
                        Tick(c, task, delay, a.Count > 2 ? a.L(2) : 0);
                        return null;
                    }
                    case "cancel": c.Cancelled = true; return null;
                    case "purge": return 0;
                }
            else if (vm.Is(o.C, "android/os/CountDownTimer"))
                switch (f.Name)
                {
                    case "start": c.Cancelled = false; c.Left = c.Total; CountDown(o, c, ++c.Run, 0); return o;
                    case "cancel": c.Cancelled = true; c.Run++; return null;
                    case "onTick": case "onFinish": return null;
                }
            else
                switch (f.Name)
                {
                    case "execute": case "executeOnExecutor": Start(o, c, (Arr)a.O[a.Count - 1]); return o;
                    case "cancel": c.Cancelled = true; return true;
                    case "isCancelled": return c.Cancelled;
                    case "publishProgress": vm.Call(o, "onProgressUpdate([Ljava/lang/Object;)V", a.O[0]); return null;
                    case "get": return c.Result;
                    case "getStatus":
                    {
                        string name = c.Finished ? "FINISHED" : c.Run > 0 ? "RUNNING" : "PENDING";
                        return Constant("android/os/AsyncTask$Status", name, new KeyValuePair<string, int>(name, c.Finished ? 2 : c.Run > 0 ? 1 : 0));
                    }
                    case "onPreExecute": case "onPostExecute": case "onProgressUpdate": case "onCancelled": return null;
                }
            return NotHere;
        }

        void Tick(Clockwork timer, Obj task, long delay, long period)
        {
            Post(() =>
            {
                if (timer.Cancelled || task.Peer as string == "cancelled") return;
                vm.Call(task, "run()V");
                if (period > 0 && !timer.Cancelled && task.Peer as string != "cancelled") Tick(timer, task, period, period);
            }, delay);
        }

        void CountDown(Obj o, Clockwork c, int run, long delay)
        {
            Post(() =>
            {
                if (c.Run != run) return;
                if (c.Left <= 0) { vm.Call(o, "onFinish()V"); return; }
                vm.Call(o, "onTick(J)V", c.Left);
                long step = Math.Max(1, Math.Min(c.Interval, c.Left));
                c.Left -= step;
                if (c.Run == run) CountDown(o, c, run, step);
            }, delay);
        }

        void Start(Obj o, Clockwork c, Arr args)
        {
            if (c.Run++ > 0) throw vm.Error("java/lang/IllegalStateException", "a tarefa já foi executada");
            vm.Call(o, "onPreExecute()V");
            Post(() =>
            {
                if (vm.Call(o, "doInBackground([Ljava/lang/Object;)java/lang/Object", args)) c.Result = vm.RO;
                Post(() =>
                {
                    c.Finished = true;
                    if (!c.Cancelled) vm.Call(o, "onPostExecute(java/lang/Object)V", c.Result);
                    else if (!vm.Call(o, "onCancelled(java/lang/Object)V", c.Result)) vm.Call(o, "onCancelled()V");
                }, 0);
            }, 0);
        }
    }
}
