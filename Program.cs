using Iot.Device.DCMotor;
//using Iot.Device.Hcsr04;
using POF.Iot.Device.Hcsr04.Esp32;
using nanoFramework.Hardware.Esp32;
using System;
using System.Device.Gpio;
using System.Device.Pwm;
using System.Diagnostics;
using System.Threading;
using UnitsNet;
using System.Collections;

namespace AlfaiateBot
{
    public enum MotorState
    {
        Stopped,
        Forward,
        Backward,
        AdjustingLeft,
        TurningLeft,
        TurningRight,
        AdjustingRight,
    }
    public class Iteration
    {
        public MotorState MotorState { get; set; }
        public double Distance { get; set; }
        public bool IsDirectionCorrection { get; set; }

        public bool IsOutcomeDecided { get; set; }
    }

    public delegate bool DecisionFunction(Iteration lastIteration);

    public class Program
    {
        // PINOUT
        const int Motor1_InA = Gpio.IO06;       // ligado a IA1
        const int Motor1_InB = Gpio.IO07;       // ligado a IB1

        const int Motor2_InA = Gpio.IO20;       // ligado a IA2
        const int Motor2_InB = Gpio.IO21;       // ligado a IB2

        const int Motor1_SpeedPin = Gpio.IO07;      // ligado a IA1
        const int Motor1_DirectionPin = Gpio.IO06;  // ligado a IB1

        const int Motor2_SpeedPin = Gpio.IO20;      // ligado a IA2
        const int Motor2_DirectionPin = Gpio.IO21;  // ligado a IB2

        //const int Motor1_InA = 6;
        //const int Motor1_InB = 7; //7;
        //const int Motor2_InA = 20; //20;
        //const int Motor2_InB = 21;

        // ESP32 DevKit: 4 is a valid GPIO pin in, some boards like Xiuxin ESP32 may require GPIO Pin 2 instead.
        const int LedPin = 8;
        //GpioPin led = s_GpioController.OpenPin(4, PinMode.Output);

        public static void Main()
        {
            Debug.WriteLine("Hello from nanoFramework!");

            Configuration.SetPinFunction(Motor1_SpeedPin, DeviceFunction.PWM1);
            Configuration.SetPinFunction(Motor2_SpeedPin, DeviceFunction.PWM2);

            /*using */
            var gpio = new GpioController();

            //using var pinADir = gpio.OpenPin(MotorA_DirectionPin, PinMode.Output);
            //using var pinASpeed = gpio.OpenPin(MotorA_SpeedPin, PinMode.Output);

            //using var pinBDir = gpio.OpenPin(MotorB_DirectionPin, PinMode.Output);
            //using var pinBSpeed = gpio.OpenPin(MotorB_SpeedPin, PinMode.Output);

            var ledPin = gpio.OpenPin(LedPin, PinMode.Output);

            //gpio.OpenPin(Motor1_InA, PinMode.Output);
            //gpio.OpenPin(Motor1_InB, PinMode.Output);
            //gpio.OpenPin(Motor2_InA, PinMode.Output);
            //gpio.OpenPin(Motor2_InB, PinMode.Output);

            //var pwmA = PwmChannel.CreateFromPin(MotorA_SpeedPin, 1000, 1.0); // 1 kHz
            //var pwmB = PwmChannel.CreateFromPin(MotorB_SpeedPin, 1000, 1.0); // 1 kHz

            //using var motorA = DCMotor.Create(pwmA, MotorA_DirectionPin, gpio, singleBiDirectionPin: true);
            //using var motorB = DCMotor.Create(pwmB, MotorB_DirectionPin, gpio, singleBiDirectionPin: true);

            using var motorA = DCMotor.Create(Motor1_SpeedPin, Motor1_DirectionPin, gpio, singleBiDirectionPin: false);
            using var motorB = DCMotor.Create(Motor2_SpeedPin, Motor2_DirectionPin, gpio, singleBiDirectionPin: false);

            var dualMotor = new DualMotor(motorB, motorA, 0.9, 0.9);

            Hcsr04 sonar = null;
            while (sonar == null)
            {
                try
                {
                    Console.WriteLine($"Initializing HCSR04 sensor...");
                    ledPin.Write(PinValue.High);

                    sonar = new Hcsr04(Gpio.IO04, Gpio.IO05);
                }
                catch (Exception ex)
                {
                    ledPin.Write(PinValue.Low);
                    Console.WriteLine($"Failed to initialize HCSR04 sensor: {ex}");

                    Thread.Sleep(500); // Wait before retrying
                }
            }
            Console.WriteLine($"HCSR04 sensor created.");
            ///*using */Hcsr04 sonar = new(Gpio.IO04, Gpio.IO05);

            var lastLedToggle = DateTime.MinValue;
            var history = new ArrayList();
            Iteration lastIteration = null;
            while (true)
            {
                if ((DateTime.UtcNow - lastLedToggle).TotalSeconds >= 2)
                {
                    lastLedToggle = DateTime.UtcNow;
                    ledPin.Toggle();
                }
                double distance;
                try
                {
                    distance = sonar.Distance.Centimeters;
                    Console.WriteLine($"Distance: {distance:F1} cm");
                }
                catch (Exception e)
                {
                    Console.WriteLine($"Error reading sensor: {e}");

                    dualMotor.Stop();

                    continue; // Skip the rest of the loop and try again
                }
                distance = distance == 0 ? int.MaxValue : distance;
                var iteration = new Iteration
                {
                    Distance = distance == 0 ? int.MaxValue : distance
                };
                if (lastIteration != null && lastIteration.IsDirectionCorrection)
                {
                    var countCurrentDirection = 0;
                    var countPreviousDirection = 0;
                    int i;
                    for (i = history.Count - 1; i >= 0; i--)
                    {
                        var item = (Iteration)history[i];
                        if (item.MotorState == lastIteration.MotorState)
                            countCurrentDirection++;
                        else
                            break;
                    }
                    var previousState = (Iteration)history[i];
                    for (int j = i; j >= 0; j--)
                    {
                        var item = (Iteration)history[j];
                        if (item.MotorState == previousState.MotorState)
                            countPreviousDirection++;
                        else
                            break;
                    }
                    if (countPreviousDirection >= countCurrentDirection && distance < 40)
                    {
                        Console.WriteLine($"Correcting direction: Maintaining direction {ToLog(lastIteration.MotorState)} for at least {countPreviousDirection} iterations and distance is {distance:F1} cm, keeping the same direction.");
                        iteration.IsDirectionCorrection = true;
                        iteration.MotorState = lastIteration.MotorState;
                        iteration.IsOutcomeDecided = true;
                    }
                }
                else if (lastIteration != null && lastIteration.MotorState != MotorState.Forward)
                {
                    if (IsDistanceDecreasing(history, x => x.MotorState != lastIteration.MotorState))
                    {
                        iteration.MotorState = lastIteration.MotorState == MotorState.TurningLeft
                            ? MotorState.TurningRight :
                                lastIteration.MotorState == MotorState.TurningRight
                                ? MotorState.TurningLeft :
                                lastIteration.MotorState == MotorState.AdjustingLeft
                                ? MotorState.AdjustingRight : MotorState.Backward;

                        Console.WriteLine($"Was {ToLog(lastIteration.MotorState)} but distance is decreasing so making a correction to {ToLog(iteration.MotorState)}");

                        iteration.IsDirectionCorrection = iteration.MotorState != MotorState.Backward;
                        iteration.IsOutcomeDecided = true;
                    }
                    else if (distance < 40)
                    {
                        Console.WriteLine($"Was {ToLog(lastIteration.MotorState)}, distance is increasing but distance {distance:F1} is not yet safe keeping {ToLog(lastIteration.MotorState)}");

                        iteration.MotorState = lastIteration.MotorState;
                        iteration.IsDirectionCorrection = false;
                        iteration.IsOutcomeDecided = true;
                    }
                }

                if (!iteration.IsOutcomeDecided)
                {
                    if (distance < 20)
                    {
                        iteration.MotorState = MotorState.TurningLeft;
                        Console.WriteLine($" Object at distance {distance:F1} {ToLog(iteration.MotorState)}");
                    }
                    else if (distance < 40)
                    {
                        iteration.MotorState = MotorState.AdjustingLeft;
                        Console.WriteLine($" Object at distance {distance:F1} {ToLog(iteration.MotorState)}");
                    }
                    else
                    {
                        iteration.MotorState = MotorState.Forward;
                        Console.WriteLine($"No object at sight distance: {distance:F1} going {ToLog(iteration.MotorState)}");
                    }
                }
                Console.WriteLine($"Final actuator result with object at distance: {distance:F1} is {ToLog(iteration.MotorState)}");

                switch (iteration.MotorState)
                {
                    case MotorState.Stopped:
                        dualMotor.Stop();
                        break;
                    case MotorState.Forward:
                        dualMotor.MoveForward();
                        break;
                    case MotorState.Backward:
                        dualMotor.MoveBackward();
                        break;
                    case MotorState.AdjustingLeft:
                        dualMotor.AdjustLeft();
                        break;
                    case MotorState.TurningLeft:
                        dualMotor.TurnLeft();
                        break;
                    case MotorState.TurningRight:
                        dualMotor.TurnRight();
                        break;
                    case MotorState.AdjustingRight:
                        dualMotor.AdjustRight();
                        break;
                    default:
                        break;
                }

                history.Add(iteration);
                if (history.Count > 100)
                {
                    history.RemoveAt(0);
                }

                lastIteration = iteration;


                Thread.Sleep(60);

                //Console.WriteLine($"Forward half speed");
                //// Velocidade para a frente (0..1)
                ////Forward(gpio);
                //motorA.Speed = 0.8;  // 50% forward
                //motorB.Speed = 0.8;  // 50% forward
                //Thread.Sleep(2000);

                //gpio.Write(LedPin, PinValue.Low);

                //Console.WriteLine($"Stop");
                //// Parar
                ////Stop(gpio);
                //motorA.Speed = 0;
                //motorB.Speed = 0;
                //Thread.Sleep(1000);

                //Console.WriteLine($"Back half speed");
                //// Mesma velocidade, mas para trás (valor negativo)
                ////Backward(gpio);
                //motorA.Speed = -0.8; // 50% backward
                //motorB.Speed = -0.8; // 50% backward
                //Thread.Sleep(2000);

                //Console.WriteLine($"Stop");
                ////Stop(gpio);
                //motorA.Speed = 0;
                //motorB.Speed = 0;
            }
        }


        private static void Forward(GpioController gpio)
        {
            // Motor 1: frente
            gpio.Write(Motor1_InA, PinValue.High);
            gpio.Write(Motor1_InB, PinValue.Low);

            // Motor 2: frente
            gpio.Write(Motor2_InA, PinValue.High);
            gpio.Write(Motor2_InB, PinValue.Low);
        }

        private static void Backward(GpioController gpio)
        {
            // Motor 1: trás
            gpio.Write(Motor1_InA, PinValue.Low);
            gpio.Write(Motor1_InB, PinValue.High);

            // Motor 2: trás
            gpio.Write(Motor2_InA, PinValue.Low);
            gpio.Write(Motor2_InB, PinValue.High);
        }

        private static void Stop(GpioController gpio)
        {
            // L9110 pára o motor se ambos os pinos estiverem Low
            gpio.Write(Motor1_InA, PinValue.Low);
            gpio.Write(Motor1_InB, PinValue.Low);
            gpio.Write(Motor2_InA, PinValue.Low);
            gpio.Write(Motor2_InB, PinValue.Low);
        }

        private static void TurnLeft(GpioController gpio)
        {
            // Motor 1 para trás, Motor 2 para a frente
            gpio.Write(Motor1_InA, PinValue.Low);
            gpio.Write(Motor1_InB, PinValue.High);

            gpio.Write(Motor2_InA, PinValue.High);
            gpio.Write(Motor2_InB, PinValue.Low);
        }

        private static void TurnRight(GpioController gpio)
        {
            // Motor 1 para a frente, Motor 2 para trás
            gpio.Write(Motor1_InA, PinValue.High);
            gpio.Write(Motor1_InB, PinValue.Low);

            gpio.Write(Motor2_InA, PinValue.Low);
            gpio.Write(Motor2_InB, PinValue.High);
        }

        public static bool IsDistanceIncreasing(IList history, DecisionFunction breakWhen)
        {
            for (int i = history.Count - 2; i >= 0; i--)
            {
                if (breakWhen((Iteration)history[i]))
                    break;
                // Use <= for "strictly increasing", < for "non-decreasing"
                if (((Iteration)history[i]).Distance <= ((Iteration)history[i + 1]).Distance)
                    return false;
            }
            return true;
        }

        public static bool IsDistanceDecreasing(IList history, DecisionFunction breakWhen)
        {
            if (history.Count < 2)
                return false;
                
            for (int i = history.Count - 2; i >= 0; i--)
            {
                if (breakWhen((Iteration)history[i]))
                    break;

                // Para estar decrescendo, history[i] deve ser MAIOR que history[i+1]
                // Se encontrarmos o contrário (menor ou igual), não está decrescendo
                if (((Iteration)history[i]).Distance <= ((Iteration)history[i + 1]).Distance)
                    return false;
            }
            return true;
        }

        public static string ToLog(MotorState state)
        {
            switch (state)
            {
                case MotorState.Stopped:
                    return nameof(MotorState.Stopped);
                case MotorState.Forward:
                    return nameof(MotorState.Forward);
                case MotorState.Backward:
                    return nameof(MotorState.Backward);
                case MotorState.AdjustingLeft:
                    return nameof(MotorState.AdjustingLeft);
                case MotorState.TurningLeft:
                    return nameof(MotorState.TurningLeft);
                case MotorState.TurningRight:
                    return nameof(MotorState.TurningRight);
                case MotorState.AdjustingRight:
                    return nameof(MotorState.AdjustingRight);
                default:
                    return state.ToString();
            }
        }

    }
}
