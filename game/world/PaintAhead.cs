#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Godot;

namespace Pb.Game.World;

/// <summary>
/// A painted picture's pixels. The painters (the creepers', the markings', the damp's and the rest) only do arithmetic,
/// so they can make these on any thread; the texture is made from them on the main one.
/// </summary>
public readonly record struct Pixels(int Width, int Height, Image.Format Format, byte[] Bytes)
{
    /// <summary>The texture, with its mipmaps (the main thread's work).</summary>
    public ImageTexture ToTexture()
    {
        Image image = Image.CreateFromData(Width, Height, false, Format, Bytes);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }
}

/// <summary>
/// The dressing's pictures painted ahead of the dressing, on other cores (Phase 7). A place's worn markings, creepers,
/// damp, graffiti, old paint and the rest are cards cut from pictures painted in code, seeded so they're the same every
/// time. Painting them was two to three seconds of the first place's ten, on the main thread, in the middle of the
/// dressing. They're wanted late and need nothing of the level but its name, so a level now begins them as soon as it
/// knows which place it is (<see cref="Begin"/>), and by the time the dressing asks (<see cref="Take"/>) the other
/// cores have them done, while the main thread was reading the data and building the world. Each picture is the same
/// as when it was painted in place: the same painter, the same seed. One nobody began is painted when it's asked for,
/// as before.
/// <para>
/// Only <see cref="Cores"/> of them are painted at a time, in the order they were begun (the order the dressing wants
/// them): painted all at once they crowded the main thread off its core, and what was saved on the dressing was half
/// lost on whatever the main thread was doing meanwhile. Whoever asks for a picture that isn't done paints too
/// instead of standing by: that picture if its turn hasn't come, else the ones waiting behind it.
/// </para>
/// </summary>
public static class PaintAhead
{
    private static readonly Queue Painting = new() { Most = Math.Clamp(System.Environment.ProcessorCount - 2, 1, 4) };

    /// <summary>
    /// How many cores paint at once: all but two (the main thread's, and one for the methods compiled and the sounds
    /// made while a level loads), at least one and at most four. <c>--paint-cores=N</c> sets it for a run (CI: with one,
    /// the dressing comes to pictures before their turn and paints them itself).
    /// </summary>
    public static int Cores
    {
        get => Painting.Most;
        set => Painting.Most = Math.Clamp(value, 1, 16);
    }

    /// <summary>
    /// For a painter that paints the parts of its picture side by side (the markings' cells): its loop's options, so
    /// the parts take their turns with the other pictures and no more than <see cref="Cores"/> are painting in all.
    /// </summary>
    public static ParallelOptions Parts => new() { TaskScheduler = Painting, MaxDegreeOfParallelism = Cores };

    private static readonly object Gate = new();
    private static readonly Dictionary<string, Task<Pixels[]>> Begun = new();

    // For the load's report: what each picture took and on which thread (those on the asking thread it painted itself,
    // having come to them before they were done), how long the dressing waited in all, and what was painted in place,
    // never begun.
    private static readonly List<(string Key, double Ms, int Thread)> Painted = new();
    private static double _waited_ms, _inPlace_ms;
    private static readonly List<(string Key, Pixels[] Ahead, Func<Pixels[]> Paint)> ToCheck = new();

    /// <summary>
    /// <c>--paint-check</c> (CI): every picture taken from another core is painted again in place and the two compared
    /// byte for byte, an error if they differ. What keeps them the same is that a painter has no state but its own and
    /// its seed's; this holds every painter to it.
    /// </summary>
    public static bool Check { get; set; }

    /// <summary>A level starts loading: its report counts from here (not what the menu's backdrop painted in place before it).</summary>
    public static void NewLoad()
    {
        lock (Gate)
        {
            Painted.Clear();
            ToCheck.Clear();
            _waited_ms = _inPlace_ms = 0;
        }
    }

    /// <summary>Begins painting <paramref name="key"/>'s pictures on another core, unless they're begun already.</summary>
    public static void Begin(string key, Func<Pixels[]> paint)
    {
        lock (Gate)
        {
            if (Begun.ContainsKey(key))
            {
                return;
            }

            Begun[key] = Task.Factory.StartNew(() =>
            {
                long from = Stopwatch.GetTimestamp();
                Pixels[] pixels = paint();
                double ms = Stopwatch.GetElapsedTime(from).TotalMilliseconds;
                lock (Gate)
                {
                    Painted.Add((key, ms, System.Environment.CurrentManagedThreadId));
                }

                return pixels;
            }, CancellationToken.None, TaskCreationOptions.DenyChildAttach, Painting);
        }
    }

    /// <summary>One picture begun ahead.</summary>
    public static void Begin(string key, Func<Pixels> paint) => Begin(key, () => new[] { paint() });

    /// <summary>
    /// <paramref name="key"/>'s pictures: the ones begun ahead (waited for if they aren't done; a painter that threw
    /// throws here, as it would have painting in place), else painted now.
    /// </summary>
    public static Pixels[] Take(string key, Func<Pixels[]> paint)
    {
        Task<Pixels[]>? begun;
        lock (Gate)
        {
            Begun.Remove(key, out begun);
        }

        long from = Stopwatch.GetTimestamp();
        if (begun is null)
        {
            Pixels[] pixels = paint();
            _inPlace_ms += Stopwatch.GetElapsedTime(from).TotalMilliseconds;
            return pixels;
        }

        // Not done yet? Then this thread paints too rather than stand and wait: the one asked for if its turn hasn't
        // come (waiting for a task that hasn't started runs it here: see Queue), and while another core is on it,
        // whatever is waiting its turn behind it.
        while (!begun.IsCompleted && Painting.RunNext())
        {
        }

        Pixels[] ahead = begun.GetAwaiter().GetResult();
        _waited_ms += Stopwatch.GetElapsedTime(from).TotalMilliseconds;
        if (Check)
        {
            // (Compared once the dressing is done, so that checking doesn't slow the dressing down and change what it
            // comes to before its turn.)
            ToCheck.Add((key, ahead, paint));
        }

        return ahead;
    }

    /// <summary>One picture, begun ahead or painted now.</summary>
    public static Pixels Take(string key, Func<Pixels> paint) => Take(key, () => new[] { paint() })[0];

    /// <summary>
    /// The load is over: what was painted ahead and what it cost, for its log line, and anything begun that the dressing
    /// never asked for (a place with no creepers) is let go.
    /// </summary>
    public static string Finish()
    {
        lock (Gate)
        {
            // One still waiting its turn loses it; one being painted finishes on its core and is dropped.
            int differ = 0;
            foreach ((string key, Pixels[] ahead, Func<Pixels[]> paint) in ToCheck)
            {
                Pixels[] here = paint();
                bool same = here.Length == ahead.Length;
                for (int i = 0; same && i < here.Length; i++)
                {
                    same = here[i].Width == ahead[i].Width && here[i].Height == ahead[i].Height && here[i].Format == ahead[i].Format &&
                           here[i].Bytes.AsSpan().SequenceEqual(ahead[i].Bytes);
                }

                if (!same)
                {
                    differ++;
                    GD.PushError($"The picture '{key}' painted ahead isn't the one painted in place");
                }
            }

            int compared = ToCheck.Count;
            ToCheck.Clear();
            int unasked = Begun.Count;
            int byAsker = Painted.Count(p => p.Thread == System.Environment.CurrentManagedThreadId);
            foreach (Task<Pixels[]> task in Begun.Values)
            {
                Painting.Forget(task);
            }

            Begun.Clear();
            string line = Painted.Count == 0 && _inPlace_ms < 0.5 && unasked == 0
                ? "nothing to paint"
                : $"{Painted.Count} pictures painted ahead on {Cores} core{(Cores == 1 ? "" : "s")} in {Painted.Sum(p => p.Ms):0} ms of theirs" +
                  (Painted.Count > 0 ? $" ({string.Join(", ", Painted.OrderByDescending(p => p.Ms).Select(p => $"{p.Key} {p.Ms:0}"))})" : "") +
                  $"; the dressing waited {_waited_ms:0} ms for them ({byAsker} it painted itself, come to before they were done)" +
                  $" and painted {_inPlace_ms:0} ms' worth in place" +
                  (unasked > 0 ? $"; {unasked} begun and not asked for" : "") +
                  (Check ? $"; {compared} painted again in place and compared: {(differ > 0 ? $"{differ} DIFFER" : compared > 0 ? "the same" : "none to compare")}" : "");
            Painted.Clear();
            _waited_ms = _inPlace_ms = 0;
            return line;
        }
    }

    /// <summary>
    /// The painting's turns: at most so many at once, first begun first, on the thread pool's threads. Whoever waits for
    /// one that hasn't started takes it out of the queue and paints it themselves.
    /// </summary>
    private sealed class Queue : TaskScheduler
    {
        private readonly LinkedList<Task> _waiting = new();
        private int _working;

        /// <summary>How many paint at once (changed between loads only).</summary>
        public int Most { get; set; } = 1;

        public override int MaximumConcurrencyLevel => Most;

        protected override void QueueTask(Task task)
        {
            lock (_waiting)
            {
                _waiting.AddLast(task);
                if (_working < Most)
                {
                    _working++;
                    ThreadPool.UnsafeQueueUserWorkItem(_ => Work(), null);
                }
            }
        }

        private void Work()
        {
            while (true)
            {
                Task task;
                lock (_waiting)
                {
                    if (_waiting.First is not { } first)
                    {
                        _working--;
                        return;
                    }

                    task = first.Value;
                    _waiting.RemoveFirst();
                }

                TryExecuteTask(task);
            }
        }

        protected override bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued) =>
            (!taskWasPreviouslyQueued || TryDequeue(task)) && TryExecuteTask(task);

        /// <summary>The next one waiting its turn, painted by the caller; false if none is waiting.</summary>
        public bool RunNext()
        {
            Task task;
            lock (_waiting)
            {
                if (_waiting.First is not { } first)
                {
                    return false;
                }

                task = first.Value;
                _waiting.RemoveFirst();
            }

            TryExecuteTask(task);
            return true;
        }

        /// <summary>A picture nobody will ask for: if its turn hasn't come, it never does.</summary>
        public void Forget(Task task) => TryDequeue(task);

        protected override bool TryDequeue(Task task)
        {
            lock (_waiting)
            {
                return _waiting.Remove(task);
            }
        }

        protected override IEnumerable<Task> GetScheduledTasks()
        {
            lock (_waiting)
            {
                return _waiting.ToArray();
            }
        }
    }
}
