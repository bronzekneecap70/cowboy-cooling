using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using CowboyCooling.Core;
using CowboyCooling.Core.Alerts;

namespace CowboyCooling.App.Controls;

/// <summary>
/// Deputy Degrees and Chilly Filly. Idle: Deputy bounces (two frames), the filly swishes her tail,
/// and Deputy says a new idle saying every 30 to 60 seconds. <see cref="Say"/> pops the bubble in
/// with a few hard steps and types the text letter by letter. When Windows animations are off,
/// both stand still and the text shows at once.
/// </summary>
public partial class DeputyCorner : UserControl
{
    private static readonly double[] PopSteps = { 0.55, 0.85, 1.06, 1.0 };

    private readonly DispatcherTimer _bounce = new() { Interval = TimeSpan.FromMilliseconds(450) };
    private readonly DispatcherTimer _tail = new() { Interval = TimeSpan.FromMilliseconds(700) };
    private readonly DispatcherTimer _idle = new();
    private readonly DispatcherTimer _pop = new() { Interval = TimeSpan.FromMilliseconds(45) };
    private readonly DispatcherTimer _type = new() { Interval = TimeSpan.FromMilliseconds(22) };
    private readonly Random _random = new();
    private string? _last;
    private int _popStep;
    private bool _up, _swish;
    private AlertLevel _level = AlertLevel.Ok;

    public DeputyCorner()
    {
        InitializeComponent();
        _bounce.Tick += (_, _) => { _up = !_up; UpdateFrames(); };
        _tail.Tick += (_, _) => { _swish = !_swish; UpdateFrames(); };
        _idle.Tick += (_, _) => { SayIdle(); ScheduleIdle(); };
        _pop.Tick += OnPopTick;
        _type.Tick += OnTypeTick;
        Deputy.MouseLeftButtonUp += (_, e) => { SayIdle(); e.Handled = true; };
        Filly.MouseLeftButtonUp += (_, e) => { Say("Chilly Filly says neigh to heat."); e.Handled = true; };
        Loaded += async (_, _) => await RideInAsync();
        Unloaded += (_, _) => { _bounce.Stop(); _tail.Stop(); _idle.Stop(); _pop.Stop(); _type.Stop(); };
    }

    private static bool Animate => SystemParameters.ClientAreaAnimation;

    /// <summary>Shows the PC's worst level on the characters (Hot and Danger: sweat, gun up, ears up).</summary>
    public void ShowLevel(AlertLevel level)
    {
        _level = level;
        UpdateFrames();
    }

    private void UpdateFrames()
    {
        var hot = _level >= AlertLevel.Hot;
        Deputy.Frame = hot ? "deputy_hot" : _up ? "deputy_idle" : "deputy_ok";
        Filly.Frame = hot ? "filly_hot" : _swish ? "filly_tail" : "filly_ok";
    }

    /// <summary>The two ride in from the right side when the program starts.</summary>
    private async Task RideInAsync()
    {
        if (Animate)
        {
            double[] xs = { 320, 230, 150, 85, 35, 8, -4, 0 };
            foreach (var x in xs) { Ride.X = x; await Task.Delay(40); }
            _bounce.Start();
            _tail.Start();
        }
        Ride.X = 0;
        Say(DeputyQuotes.Catchphrase);
        ScheduleIdle();
    }

    private void ScheduleIdle()
    {
        _idle.Stop();
        _idle.Interval = TimeSpan.FromSeconds(_random.Next(30, 61));
        _idle.Start();
    }

    private void SayIdle() => Say(_last = DeputyQuotes.NextIdle(_random, _last));

    /// <summary>Shows a new speech bubble. The pixel font writes it in capital letters.</summary>
    public void Say(string text)
    {
        _pop.Stop();
        _type.Stop();
        Bubble.Visibility = Visibility.Visible;
        BubbleText.Text = text;
        ScheduleIdle();

        if (!Animate)
        {
            BubbleScale.ScaleX = BubbleScale.ScaleY = 1;
            BubbleText.VisibleChars = int.MaxValue;
            return;
        }

        BubbleText.VisibleChars = 0;
        _popStep = 0;
        BubbleScale.ScaleX = BubbleScale.ScaleY = PopSteps[0];
        _pop.Start();
    }

    private void OnPopTick(object? sender, EventArgs e)
    {
        _popStep++;
        if (_popStep >= PopSteps.Length)
        {
            _pop.Stop();
            BubbleText.UpdateLayout(); // wraps the text so TotalChars is known
            _type.Start();
            return;
        }
        BubbleScale.ScaleX = BubbleScale.ScaleY = PopSteps[_popStep];
    }

    private void OnTypeTick(object? sender, EventArgs e)
    {
        BubbleText.VisibleChars += 2;
        if (BubbleText.VisibleChars >= BubbleText.TotalChars)
        {
            BubbleText.VisibleChars = int.MaxValue;
            _type.Stop();
        }
    }
}
