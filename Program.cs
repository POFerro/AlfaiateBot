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

namespace AlfaiateBot
{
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

            var dualMotor = new DualMotor(motorB, motorA, 1.0, 0.9);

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
            while (true)
            {
                if ((DateTime.UtcNow - lastLedToggle).TotalSeconds >= 1)
                {
                    lastLedToggle = DateTime.UtcNow;
                    ledPin.Toggle();
                }
                Length distance;
                try
                {
                    distance = sonar.Distance;
                    Console.WriteLine($"Distance: {distance.Centimeters:F1} cm");
                }
                catch (Exception e)
                {
                    Console.WriteLine($"Error reading sensor: {e}");

                    dualMotor.Stop();

                    continue; // Skip the rest of the loop and try again
                }

                if (distance.Centimeters == 0)
                {
                    dualMotor.MoveForward();
                }
                else if (distance.Centimeters < 20)
                {
                    dualMotor.TurnLeft(0.8);
                }
                else if (distance.Centimeters < 40)
                {
                    dualMotor.AdjustLeft(0.8);
                }
                else
                {
                    dualMotor.MoveForward();
                }

                Thread.Sleep(50);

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
    }
}
