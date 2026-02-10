using System;
using System.Device.Gpio;
using System.Device.Model;
using System.Diagnostics;
using System.Threading;
using UnitsNet;

public sealed class Hcsr04Interrupt : IDisposable
{
    private readonly GpioController _gpio;
    private readonly int _trig, _echo;

    private long _tStart;
    private long _tEnd;
    private readonly AutoResetEvent _done = new AutoResetEvent(false);

    public Hcsr04Interrupt(int trigPin, int echoPin, GpioController? gpio = null)
    {
        _gpio = gpio ?? new GpioController();
        _trig = trigPin;
        _echo = echoPin;

        _gpio.OpenPin(_trig, PinMode.Output);
        _gpio.Write(_trig, PinValue.Low);

        _gpio.OpenPin(_echo, PinMode.InputPullDown);

        _gpio.RegisterCallbackForPinValueChangedEvent(_echo, PinEventTypes.Rising, EchoEdge);
        _gpio.RegisterCallbackForPinValueChangedEvent(_echo, PinEventTypes.Falling, EchoEdge);
    }

    private void EchoEdge(object sender, PinValueChangedEventArgs e)
    {
        long t = Stopwatch.GetTimestamp();

        if (e.ChangeType == PinEventTypes.Rising)
        {
            _tStart = t;
        }
        else if (e.ChangeType == PinEventTypes.Falling)
        {
            _tEnd = t;
            _done.Set();
        }
    }

    public bool TryGetDistance(out Length distance, int timeoutMs = 100)
    {
        distance = default;

        _gpio.Write(_trig, PinValue.Low);
        Thread.Sleep(1);

        // Pulso TRIG ~10us (busy-wait)
        _gpio.Write(_trig, PinValue.High);
        Thread.Sleep(1);
        //DelayMicroseconds(10);
        _gpio.Write(_trig, PinValue.Low);

        if (!_done.WaitOne(timeoutMs, false))
            return false;

        long dt = _tEnd - _tStart;
        if (dt <= 0) return false;

        double seconds = (double)dt / Stopwatch.Frequency;

        // distância = (tempo / 2) * velocidade do som
        double meters = (seconds / 2.0) * 340.29;

        if (meters < 0 || meters > 4.0) return false;

        distance = Length.FromMeters(meters);
        return true;
    }

    /// <summary>
    /// Gets the current distance, usual range from 2 cm to 400 cm.
    /// </summary>
    [Telemetry]
    public Length Distance => GetDistance();

    /// <summary>
    /// Gets the current distance, usual range from 2 cm to 400 cm.
    /// </summary>
    private Length GetDistance()
    {
        // Retry at most 10 times.
        // Try method will fail when context switch occurs in the wrong moment
        // or something else (i.e. JIT, extra workload) causes extra delay.
        // Other situation is when distance is changing rapidly (i.e. moving hand in front of the sensor)
        // which is causing invalid readings.
        for (int i = 0; i < 10; i++)
        {
            if (TryGetDistance(out Length result))
            {
                return result;
            }
            Console.WriteLine($"Warning, could not retreive sonar reading, retrying {i} time");
        }

        throw new InvalidOperationException("Could not get reading from the sensor");
    }

    private static void DelayMicroseconds(int us)
    {
        long start = Stopwatch.GetTimestamp();
        long target = start + (long)(Stopwatch.Frequency * (us / 1_000_000.0));
        while (Stopwatch.GetTimestamp() < target) { }
    }

    public void Dispose()
    {
        if (_gpio.IsPinOpen(_echo)) _gpio.ClosePin(_echo);
        if (_gpio.IsPinOpen(_trig)) _gpio.ClosePin(_trig);
    }
}
