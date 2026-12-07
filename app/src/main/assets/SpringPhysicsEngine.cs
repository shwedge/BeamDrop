using System;

namespace BeamDropWindows
{
    public enum DesktopLandingAnchor
    {
        TopRightIcons = 0,
        BeamDropWindow = 1,
        TrayCorner = 2
    }

    public class AnimationLabConfig
    {
        public double WaveDurationMs { get; set; }
        public double RefractionStrength { get; set; }
        public double ChromaticSplit { get; set; }
        public double EdgeBloomIntensity { get; set; }
        public double SpringStiffness { get; set; }
        public double SpringDamping { get; set; }
        public string EdgeSide { get; set; }
        public DesktopLandingAnchor LandingAnchor { get; set; }
        public bool DebugHudEnabled { get; set; }

        public AnimationLabConfig()
        {
            WaveDurationMs = 750.0;
            RefractionStrength = 0.035;
            ChromaticSplit = 0.014;
            EdgeBloomIntensity = 0.95;
            SpringStiffness = 260.0;
            SpringDamping = 22.0;
            EdgeSide = "PHONE_LEFT_PC_RIGHT";
            LandingAnchor = DesktopLandingAnchor.TopRightIcons;
            DebugHudEnabled = false;
        }
    }

    /// <summary>
    /// High-precision deltaTime-driven Semi-Implicit Euler spring trajectory solver
    /// matching Phase 3 (22deg -> 0deg 3D peel &amp; 1.0x -> 1.18x) and Phase 4
    /// (momentum trajectory -> 1.18x -> 0.42x arc onto configured landing anchor).
    /// </summary>
    public class SpringTrajectoryState
    {
        public bool IsActive { get; private set; }
        public double ElapsedSec { get; private set; }
        public double PosX { get; private set; }
        public double PosY { get; private set; }
        public double VelX { get; private set; }
        public double VelY { get; private set; }
        public double Scale { get; private set; }
        public double RotateYDeg { get; private set; }
        public double Opacity { get; private set; }
        public bool HasReachedAnchor { get; private set; }

        private double _glideTargetX;
        private double _glideTargetY;
        private double _anchorTargetX;
        private double _anchorTargetY;
        private double _enterFromRightSign; // +1 if entering from right bezel, -1 if from left bezel

        private double _arcStartX;
        private double _arcStartY;
        private bool _arcInitialized;

        public void LaunchFromBezel(
            bool enterFromRightEdge,
            double screenW,
            double screenH,
            double yNorm,
            double cardW,
            double cardH,
            double velocityXNorm,
            double velocityYNorm,
            DesktopLandingAnchor anchor,
            double windowCenterX,
            double windowCenterY)
        {
            IsActive = true;
            HasReachedAnchor = false;
            _arcInitialized = false;
            ElapsedSec = 0.0;

            _enterFromRightSign = enterFromRightEdge ? 1.0 : -1.0;
            double originY = Math.Max(cardH * 0.6, Math.Min(screenH - cardH * 0.6, yNorm * screenH));

            // Spawn just outside matching bezel
            PosX = enterFromRightEdge ? (screenW + 24.0) : (-cardW - 24.0);
            PosY = originY - cardH * 0.5;

            double inwardSpeed = Math.Max(780.0, Math.Min(2400.0, Math.Abs(velocityXNorm) * 1150.0 + 680.0));
            VelX = enterFromRightEdge ? -inwardSpeed : inwardSpeed;
            VelY = Math.Max(-800.0, Math.Min(800.0, velocityYNorm * 650.0));

            // Organic desktop glide rest spot
            _glideTargetX = enterFromRightEdge
                ? Math.Max(screenW * 0.56, screenW - cardW - 140.0)
                : Math.Min(screenW * 0.28, 140.0);
            _glideTargetY = Math.Max(80.0, Math.Min(screenH - cardH - 120.0, PosY + VelY * 0.14));

            // Target final anchor coordinate (Phase 4 landing)
            if (anchor == DesktopLandingAnchor.TrayCorner)
            {
                _anchorTargetX = screenW - cardW * 0.5 - 64.0;
                _anchorTargetY = screenH - cardH * 0.5 - 52.0;
            }
            else if (anchor == DesktopLandingAnchor.BeamDropWindow && windowCenterX > 40.0 && windowCenterY > 40.0)
            {
                _anchorTargetX = windowCenterX - cardW * 0.5;
                _anchorTargetY = windowCenterY - cardH * 0.5;
            }
            else // TopRightIcons
            {
                _anchorTargetX = screenW - cardW * 0.5 - 88.0;
                _anchorTargetY = 64.0;
            }

            Scale = 1.0;
            RotateYDeg = enterFromRightEdge ? 22.0 : -22.0;
            Opacity = 1.0;
        }

        public void Step(double dtSec, double stiffness, double damping, bool keepAliveForTransfer)
        {
            if (!IsActive) return;
            double dt = Math.Max(0.0005, Math.Min(0.033, dtSec));
            ElapsedSec += dt;

            const double mass = 1.0;
            const double peelDuration = 0.22;
            const double glidePhaseEnd = 0.30;
            const double arcDuration = 0.32;

            // Phase 3 (0ms -> 220ms): 3D Y-axis perspective rotation flattening +/-22deg -> 0deg & 1.0x -> 1.18x
            if (ElapsedSec <= peelDuration)
            {
                double u = ElapsedSec / peelDuration;
                double ease = 1.0 - Math.Pow(1.0 - u, 3.0);
                RotateYDeg = (_enterFromRightSign * 22.0) * (1.0 - ease);
                Scale = 1.0 + 0.18 * ease;
            }
            else
            {
                RotateYDeg = 0.0;
            }

            if (ElapsedSec < glidePhaseEnd)
            {
                // Semi-implicit Euler spring integration toward desktop glide target
                double forceX = stiffness * (_glideTargetX - PosX) - damping * VelX;
                double forceY = stiffness * (_glideTargetY - PosY) - damping * VelY;
                VelX += (forceX / mass) * dt;
                VelY += (forceY / mass) * dt;
                PosX += VelX * dt;
                PosY += VelY * dt;
            }
            else
            {
                if (!_arcInitialized)
                {
                    _arcInitialized = true;
                    _arcStartX = PosX;
                    _arcStartY = PosY;
                }

                double arcT = Math.Min(1.0, (ElapsedSec - glidePhaseEnd) / arcDuration);
                double arcEase = 1.0 - Math.Pow(1.0 - arcT, 3.0);
                double arcLift = Math.Sin(arcT * Math.PI) * -44.0;

                PosX = _arcStartX + (_anchorTargetX - _arcStartX) * arcEase;
                PosY = _arcStartY + (_anchorTargetY - _arcStartY) * arcEase + arcLift;
                Scale = 1.18 + (0.42 - 1.18) * arcEase;

                if (arcT >= 1.0)
                {
                    HasReachedAnchor = true;
                    if (!keepAliveForTransfer)
                    {
                        double fadeElapsed = ElapsedSec - (glidePhaseEnd + arcDuration);
                        if (fadeElapsed >= 0.28)
                        {
                            Opacity = 0.0;
                            IsActive = false;
                        }
                        else
                        {
                            Opacity = 1.0 - (fadeElapsed / 0.28);
                        }
                    }
                    else
                    {
                        Opacity = 0.96;
                    }
                }
            }
        }

        public void ForceFadeOut()
        {
            IsActive = false;
            Opacity = 0.0;
        }
    }
}
