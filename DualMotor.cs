using Iot.Device.DCMotor;
using System;

namespace AlfaiateBot
{
    public class DualMotor
    {
        public double MaxForwardSpeed { get; set; }
        public double MaxLateralSpeed { get; set; }

        private readonly DCMotor leftWheel;
        private readonly DCMotor rightWheel;

        public DualMotor(DCMotor leftWheel, DCMotor rightWheel, double maxForwardSpeed, double maxLateralSpeed)
        {
            this.leftWheel = leftWheel;
            this.rightWheel = rightWheel;

            this.MaxForwardSpeed = maxForwardSpeed;
            this.MaxLateralSpeed = maxLateralSpeed;
        }

        public void Stop()
        {
            leftWheel.Speed = 0;
            rightWheel.Speed = 0;
        }
        public void MoveForward(double speedPercentage = 1.0)
        {
            leftWheel.Speed = speedPercentage * MaxForwardSpeed;
            rightWheel.Speed = speedPercentage * MaxForwardSpeed;
        }
        public void MoveBackward(double speedPercentage = 1.0)
        {
            leftWheel.Speed = -speedPercentage * MaxForwardSpeed;
            rightWheel.Speed = -speedPercentage * MaxForwardSpeed;
        }

        public void TurnLeft(double speedPercentage = 1.0)
        {
            leftWheel.Speed = -speedPercentage * MaxLateralSpeed;
            rightWheel.Speed = speedPercentage * MaxLateralSpeed;
        }

        public void TurnRight(double speedPercentage = 1.0)
        {
            leftWheel.Speed = speedPercentage * MaxLateralSpeed;
            rightWheel.Speed = -speedPercentage * MaxLateralSpeed;
        }

        public void AdjustLeft(double forwardPercentage = 1.0, double divideFactor = 2.0)
        {
            leftWheel.Speed = forwardPercentage * MaxForwardSpeed / divideFactor;
            rightWheel.Speed = forwardPercentage * MaxForwardSpeed;
        }

        public void AdjustRight(double forwardPercentage = 1.0, double divideFactor = 2.0)
        {
            leftWheel.Speed = forwardPercentage * MaxForwardSpeed;
            rightWheel.Speed = forwardPercentage * MaxForwardSpeed / divideFactor;
        }
    }
}
