using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace WellnessFlag;

// Articulated, anatomically proportioned side-profile runner (facing right) with
// speed-coupled jogging biomechanics, 2-bone IK for the pole grip, and living idle motion.
internal sealed class RunnerCharacter
{
    public const double HipX = 395;
    public const double HipY = 197;
    private const double ThighLength = 45;
    private const double ShinLength = 41;
    private const double TorsoLength = 57;
    private const double UpperArmLength = 27.5;
    private const double ForearmLength = 25.5;
    private const double FarUpperArmLength = 26.5;
    private const double FarForearmLength = 26.0;
    private const double TrackContactY = 290.5;
    private const double StrideDistance = 136.8;
    private const double PoleCenterX = 370.5;
    private const double PoleGripRestY = 100;
    private const double PoleGripRunY = 109;

    // 8-phase periodic gait keyframes (0 = contact, 1 = mid-stance load, 3 = toe-off, 5 = heel kick, 7 = paw-back).
    private static readonly double[] ThighKeys = { -30, -14, 4, 23, 18, -4, -30, -35 };
    private static readonly double[] KneeKeys = { 16, 30, 20, 11, 56, 88, 62, 28 };
    private static readonly double[] AnkleKeys = { 4, -16, -16, 16, 18, 4, -6, -2 };
    private static readonly double[] NearShoulderKeys = { 32, 20, -4, -28, -34, -18, 8, 28 };
    private static readonly double[] NearElbowKeys = { -72, -76, -86, -98, -102, -94, -82, -74 };

    private readonly bool girl;
    private readonly Ellipse groundShadow;
    private readonly ScaleTransform shadowScale = new ScaleTransform(1, 1);
    private readonly TranslateTransform shadowShift = new TranslateTransform();
    private readonly TranslateTransform flagMove = new TranslateTransform();
    private readonly TranslateTransform pelvisMove = new TranslateTransform();
    private readonly RotateTransform torsoLean = new RotateTransform(1.5, HipX, HipY);
    private readonly TranslateTransform breathShift = new TranslateTransform();
    private readonly TranslateTransform packBounce = new TranslateTransform();
    private readonly RotateTransform headTilt = new RotateTransform(-1.0, 0, 0);
    private readonly ScaleTransform eyeBlink = new ScaleTransform(1, 1, 8.6, -21.5);
    private readonly RotateTransform ponytailRoot = new RotateTransform(0, -6.5, -24.5);
    private readonly RotateTransform ponytailTip = new RotateTransform(0, -15.5, -21.0);

    private readonly RotateTransform farThigh = new RotateTransform(0, HipX, HipY);
    private readonly RotateTransform farKnee = new RotateTransform(0, HipX, HipY + ThighLength);
    private readonly RotateTransform farAnkle = new RotateTransform(0, HipX, HipY + ThighLength + ShinLength);
    private readonly RotateTransform nearThigh = new RotateTransform(0, HipX, HipY);
    private readonly RotateTransform nearKnee = new RotateTransform(0, HipX, HipY + ThighLength);
    private readonly RotateTransform nearAnkle = new RotateTransform(0, HipX, HipY + ThighLength + ShinLength);

    private readonly TranslateTransform nearShoulderPos = new TranslateTransform(HipX + 2, HipY - TorsoLength);
    private readonly RotateTransform nearShoulderRot = new RotateTransform(10, 0, 0);
    private readonly RotateTransform nearElbowRot = new RotateTransform(-22, 0, UpperArmLength);

    private readonly TranslateTransform farShoulderPos = new TranslateTransform(HipX - 2, HipY - TorsoLength + 1);
    private readonly RotateTransform farShoulderRot = new RotateTransform(0, 0, 0);
    private readonly TranslateTransform farElbowPos = new TranslateTransform(0, 0);
    private readonly RotateTransform farElbowRot = new RotateTransform(0, 0, 0);
    private readonly TranslateTransform farHandPos = new TranslateTransform(PoleCenterX, PoleGripRestY);
    private readonly TranslateTransform farFingersPos = new TranslateTransform(PoleCenterX, PoleGripRestY);

    private double gaitPhase = 0.2;
    private double runBlend;
    private double idleClock;
    private double blinkClock = 2.4;
    private double ponytailAngle, ponytailVel;
    private double poleBobY;

    public Canvas FlagHost { get; } = new Canvas();
    public double FrontFootX { get; private set; }
    public double BackFootX { get; private set; }

    public RunnerCharacter(Canvas host, bool girl, Color shirtLight, Color shirtMid, Color shirtDark, Color shirtDeep)
    {
        this.girl = girl;

        // Ground shadow stays pinned to the red track and adapts width/opacity with stride & flight.
        var shadowTransforms = new TransformGroup();
        shadowTransforms.Children.Add(shadowScale);
        shadowTransforms.Children.Add(shadowShift);
        groundShadow = new Ellipse
        {
            Width = 64,
            Height = 7.5,
            Fill = Radial(Color.FromArgb(0x46, 0x16, 0x1A, 0x20), Color.FromArgb(0x00, 0x16, 0x1A, 0x20), new Point(0.5, 0.5)),
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = shadowTransforms,
            IsHitTestVisible = false
        };
        Place(host, groundShadow, HipX - 31, TrackContactY - 3.2);

        // Palette with consistent upper-front-right daylight lighting.
        // Limbs use horizontal cross-shading (angle 180) so bent elbows and knees blend seamlessly.
        Brush skinNear = Linear(Color.FromRgb(0xF5, 0xC9, 0xAA), Color.FromRgb(0xE8, 0xB1, 0x8F), Color.FromRgb(0xCC, 0x91, 0x6F), 180);
        Brush skinFar = Linear(Color.FromRgb(0xD3, 0x9B, 0x7A), Color.FromRgb(0xBC, 0x82, 0x62), Color.FromRgb(0x9E, 0x67, 0x4A), 180);
        Brush topNear = Linear(shirtLight, shirtMid, shirtDark, 165);
        Brush topFar = Linear(shirtMid, shirtDark, shirtDeep, 165);
        Brush pantsNear = girl
            ? Linear(Color.FromRgb(0x63, 0x73, 0x88), Color.FromRgb(0x49, 0x56, 0x68), Color.FromRgb(0x31, 0x3A, 0x47), 180)
            : Linear(Color.FromRgb(0xA9, 0x92, 0x70), Color.FromRgb(0x8A, 0x74, 0x54), Color.FromRgb(0x63, 0x51, 0x39), 180);
        Brush pantsFar = girl
            ? Linear(Color.FromRgb(0x48, 0x54, 0x66), Color.FromRgb(0x35, 0x3F, 0x4E), Color.FromRgb(0x23, 0x2A, 0x35), 180)
            : Linear(Color.FromRgb(0x82, 0x6D, 0x4F), Color.FromRgb(0x69, 0x57, 0x3F), Color.FromRgb(0x4C, 0x3E, 0x2C), 180);
        Brush shoeNear = Linear(Color.FromRgb(0x76, 0x80, 0x8B), Color.FromRgb(0x52, 0x5B, 0x65), Color.FromRgb(0x39, 0x40, 0x48), 115);
        Brush shoeFar = Linear(Color.FromRgb(0x5B, 0x63, 0x6D), Color.FromRgb(0x41, 0x48, 0x50), Color.FromRgb(0x2D, 0x32, 0x38), 115);
        Color accentColor = girl ? Color.FromRgb(0xE4, 0x68, 0x5A) : Color.FromRgb(0xDF, 0x8D, 0x36);
        Brush accent = Linear(Lighten(accentColor, 0.14), accentColor, Darken(accentColor, 0.22), 110);
        Brush accentDark = Solid(Darken(accentColor, 0.26));
        Brush packFill = girl
            ? Linear(Color.FromRgb(0xE6, 0xB6, 0x4F), Color.FromRgb(0xCF, 0x9B, 0x32), Color.FromRgb(0xA6, 0x7A, 0x22), 135)
            : Linear(Color.FromRgb(0xDC, 0x7D, 0x3E), Color.FromRgb(0xC2, 0x62, 0x28), Color.FromRgb(0x96, 0x49, 0x1D), 135);
        Brush packShade = girl
            ? Linear(Color.FromRgb(0xBE, 0x8D, 0x2B), Color.FromRgb(0x9A, 0x6F, 0x1E), Color.FromRgb(0x7A, 0x56, 0x16), 135)
            : Linear(Color.FromRgb(0xAA, 0x53, 0x20), Color.FromRgb(0x88, 0x40, 0x18), Color.FromRgb(0x6C, 0x31, 0x12), 135);

        // 1. Far arm (behind pole and torso; driven by 2-bone IK to pole grip).
        var farArmLayer = new Canvas { IsHitTestVisible = false };
        farArmLayer.Children.Add(BuildFarUpperArm(topFar, skinFar, Solid(shirtDeep)));
        farArmLayer.Children.Add(BuildFarForearm(skinFar));
        farArmLayer.Children.Add(BuildFarPalm(skinFar));
        host.Children.Add(farArmLayer);

        // 2. Flag & wood flagpole host (flag layers are added into FlagHost by ReminderWindow).
        FlagHost.RenderTransform = flagMove;
        host.Children.Add(FlagHost);

        // 3. Curled far fingers wrapping in front of the flagpole so the grip reads realistically.
        host.Children.Add(BuildFarFingers(skinNear, skinFar));

        // 4. Articulated body root (pelvisMove keeps feet cleanly anchored to the track).
        var body = new Canvas { RenderTransform = pelvisMove, IsHitTestVisible = false };
        host.Children.Add(body);

        // Far leg (darker depth tone).
        body.Children.Add(BuildLeg(farThigh, farKnee, farAnkle, pantsFar, skinFar, shoeFar, accentDark, shirtMid, isFar: true));

        // Solid pelvis bridge so extreme stride angles never reveal a gap at the hip.
        AddPath(body, "M 384,187 C 383,198 386,208 395,208 C 403,208 406,199 405,187 Z", pantsFar);

        // Near leg (lit foreground tone).
        body.Children.Add(BuildLeg(nearThigh, nearKnee, nearAnkle, pantsNear, skinNear, shoeNear, accent, shirtLight, isFar: false));

        // Torso, backpack, neck, head, face, hair/cap (pivots around hip for dynamic running lean).
        var torso = BuildTorsoGroup(topNear, Solid(shirtDark), Solid(shirtDeep), Solid(shirtLight),
            skinNear, skinFar, packFill, packShade, accent, accentColor);
        body.Children.Add(torso);

        // Near arm sits above both torso and near leg so it swings cleanly across the hip.
        body.Children.Add(BuildNearArm(topNear, Solid(shirtDark), Solid(shirtLight), skinNear));

        // Start in a crisp, grounded resting pose (also used directly when Windows animations are off).
        ApplyPose(0, 0, 0, 0);
    }

    // Adds the wooden flagpole and gold finial on top of the flag cloth inside FlagHost.
    public void AddPole()
    {
        var pole = new Rectangle
        {
            Width = 5.2,
            Height = 216,
            RadiusX = 2.6,
            RadiusY = 2.6,
            IsHitTestVisible = false,
            Fill = Linear(Color.FromRgb(0xC8, 0x9E, 0x6A), Color.FromRgb(0x9C, 0x71, 0x45), Color.FromRgb(0x5E, 0x3E, 0x22), 180)
        };
        Place(FlagHost, pole, PoleCenterX - 2.6, 22);
        // Specular highlight along the sun-facing edge of the wooden pole.
        Place(FlagHost, new Rectangle
        {
            Width = 1.2,
            Height = 210,
            RadiusX = 0.6,
            RadiusY = 0.6,
            IsHitTestVisible = false,
            Fill = Solid(Color.FromArgb(0x55, 0xFF, 0xF0, 0xD2))
        }, PoleCenterX + 0.6, 24);
        // Brass collar & finial sphere at the top of the staff.
        Place(FlagHost, new Rectangle
        {
            Width = 6.6,
            Height = 3.2,
            RadiusX = 1.2,
            RadiusY = 1.2,
            IsHitTestVisible = false,
            Fill = Linear(Color.FromRgb(0xF6, 0xDA, 0x86), Color.FromRgb(0xC2, 0x97, 0x3E), Color.FromRgb(0x7D, 0x5D, 0x20), 0)
        }, PoleCenterX - 3.3, 22.5);
        Place(FlagHost, new Ellipse
        {
            Width = 9.5,
            Height = 9.5,
            IsHitTestVisible = false,
            Fill = Radial(Color.FromRgb(0xFF, 0xF1, 0xBC), Color.FromRgb(0xA6, 0x7D, 0x2C), new Point(0.35, 0.28))
        }, PoleCenterX - 4.75, 14.5);
    }

    // Starts the character already mid-stride offscreen so they enter cleanly running.
    public void StartRunning()
    {
        runBlend = 1;
        ApplyPose(0, gaitPhase, 1, 1);
    }

    public void Update(double dt, double deltaDesignX, double speedRatio, bool activeRun)
    {
        idleClock += dt;

        // Smoothly transition between standing poise (0) and full running gait (1).
        double targetBlend = activeRun ? Math.Clamp(speedRatio / 0.28, 0, 1) : 0;
        double blendRate = targetBlend > runBlend ? 7.5 : 5.5;
        runBlend += (targetBlend - runBlend) * (1 - Math.Exp(-dt * blendRate));
        if (runBlend < 0.002 && !activeRun) runBlend = 0;

        // Advance gait phase in lockstep with horizontal distance so feet never skate on the track.
        if (deltaDesignX > 0 && runBlend > 0.01)
            gaitPhase = (gaitPhase + (2 * Math.PI / StrideDistance) * deltaDesignX) % (2 * Math.PI);

        // Occasional natural eye blink every ~3.4–4.6 seconds.
        blinkClock -= dt;
        if (blinkClock < -0.15) blinkClock = 3.4 + 1.2 * Math.Abs(Math.Sin(idleClock * 1.37));
        double blinkFactor = 1;
        if (blinkClock < 0)
        {
            double u = -blinkClock / 0.15; // 0 -> 1 across 150ms blink
            double close = Math.Sin(Math.Clamp(u, 0, 1) * Math.PI);
            blinkFactor = Math.Max(0.08, 1 - 0.92 * close);
        }
        eyeBlink.ScaleY = blinkFactor;

        ApplyPose(dt, gaitPhase, runBlend, speedRatio);
    }

    private void ApplyPose(double dt, double p, double run, double speedRatio)
    {
        // Natural staggered athletic stance when resting so both shoes sit cleanly on the track.
        const double restNearThigh = -7.5, restNearKnee = 11.5, restNearAnkle = -4.0;
        const double restFarThigh = 6.5, restFarKnee = 4.5, restFarAnkle = -11.0;

        double nearThighRun = EvalPeriodic(ThighKeys, p);
        double nearKneeRun = EvalPeriodic(KneeKeys, p);
        double nearAnkleRun = EvalPeriodic(AnkleKeys, p);
        double farThighRun = EvalPeriodic(ThighKeys, p + Math.PI);
        double farKneeRun = EvalPeriodic(KneeKeys, p + Math.PI);
        double farAnkleRun = EvalPeriodic(AnkleKeys, p + Math.PI);

        double nt = Lerp(restNearThigh, nearThighRun, run);
        double nk = Lerp(restNearKnee, nearKneeRun, run);
        double na = Lerp(restNearAnkle, nearAnkleRun, run);
        double ft = Lerp(restFarThigh, farThighRun, run);
        double fk = Lerp(restFarKnee, farKneeRun, run);
        double fa = Lerp(restFarAnkle, farAnkleRun, run);

        nearThigh.Angle = nt;
        nearKnee.Angle = nk;
        nearAnkle.Angle = na;
        farThigh.Angle = ft;
        farKnee.Angle = fk;
        farAnkle.Angle = fa;

        // Forward kinematics of both feet to keep the stance sole flush on the red track.
        var nearExt = FootExtents(nt, nk, na);
        var farExt = FootExtents(ft, fk, fa);
        FrontFootX = Math.Max(nearExt.maxX, farExt.maxX);
        BackFootX = Math.Min(nearExt.minX, farExt.minX);
        double lowestFootY = Math.Max(nearExt.maxY, farExt.maxY);

        // Brief light athletic flight phase right after each toe-off (~3.6/8 and ~7.6/8).
        double flightWave = Math.Pow(Math.Max(0, Math.Sin(2 * p - 1.95)), 1.8);
        double flightLift = -3.8 * run * Math.Clamp(0.65 + 0.35 * speedRatio, 0.5, 1.15) * flightWave;
        double basePelvisY = TrackContactY - lowestFootY;
        double py = basePelvisY + flightLift;
        pelvisMove.Y = py;

        // Ground shadow stays on the track, widening with stride spread and softening slightly in flight.
        double spread = Math.Abs(nearExt.midX - farExt.midX);
        shadowScale.ScaleX = 0.72 + Math.Min(0.68, spread / 52.0);
        shadowScale.ScaleY = 1.0 - 0.14 * flightWave * run;
        shadowShift.X = ((nearExt.midX + farExt.midX) * 0.5 - HipX) * 0.6;
        groundShadow.Opacity = 0.88 - 0.28 * flightWave * run;

        // Dynamic forward running lean + subtle stride pitch + gentle breathing when idle.
        double breath = Math.Sin(idleClock * 1.95);
        double stridePitch = 1.9 * Math.Sin(2 * p - 0.55) * run;
        double leanDeg = Lerp(1.4 + 0.45 * breath, 10.5 + stridePitch, run);
        torsoLean.Angle = leanDeg;

        // Subtle ribcage lift when breathing at rest (feet stay 100% grounded!).
        double breathY = -0.85 * (0.5 + 0.5 * breath) * (1 - run * 0.75);
        breathShift.Y = breathY;

        // Head counter-rotates to stay level on the horizon, with subtle inertial nod & idle poise.
        double headNod = -1.6 * Math.Sin(2 * p - 1.1) * run + 0.9 * Math.Sin(idleClock * 1.15) * (1 - run);
        headTilt.Angle = -leanDeg * 0.82 + headNod;

        // Secondary bounce on the daypack so it feels like real mass.
        packBounce.Y = -1.9 * Math.Sin(2 * p - 1.35) * run;

        // Near arm counter-swings opposite the near leg with natural elbow flexion & breathing settle.
        double restShoulder = 8.5 + 1.4 * breath;
        double restElbow = -21.0 - 1.5 * breath;
        nearShoulderRot.Angle = Lerp(restShoulder, EvalPeriodic(NearShoulderKeys, p), run);
        nearElbowRot.Angle = Lerp(restElbow, EvalPeriodic(NearElbowKeys, p), run);

        // Place near shoulder at the exact transformed shoulder point on the leaning torso (body-local coords).
        Point nearSh = TorsoPoint(2.5, -TorsoLength + breathY, leanDeg, 0);
        nearShoulderPos.X = nearSh.X;
        nearShoulderPos.Y = nearSh.Y;

        // Gentle damped vertical follow on the flagpole so pole + flag feel alive in the runner's hand.
        double targetPoleY = (py * 0.35 + 0.55 * breathY) * (0.35 + 0.65 * run);
        if (dt > 0) poleBobY += (targetPoleY - poleBobY) * (1 - Math.Exp(-dt * 12));
        else poleBobY = targetPoleY;
        flagMove.Y = poleBobY;

        // 2-bone analytical IK for the far arm so the hand stays locked to the wood pole and the elbow stays clear of it.
        Point farSh = TorsoPoint(0.5, -TorsoLength + 1.5 + breathY, leanDeg, py);
        double gripY = Lerp(PoleGripRestY, PoleGripRunY, run) + poleBobY;
        Point grip = new Point(PoleCenterX + 1.8, gripY);
        SolveFarArmIK(farSh, grip);

        // Girl's ponytail secondary spring sway (bounces behind strides; sways softly in idle breeze).
        if (girl)
        {
            double targetTail = run > 0.02
                ? 11 * run + 15 * run * Math.Sin(2 * p - 1.45)
                : 3.5 * Math.Sin(idleClock * 2.4) + 1.8 * Math.Sin(idleClock * 4.1);
            if (dt > 0)
            {
                double accel = (targetTail - ponytailAngle) * 58 - ponytailVel * 7.5;
                ponytailVel += accel * dt;
                ponytailAngle += ponytailVel * dt;
            }
            else ponytailAngle = targetTail;
            ponytailRoot.Angle = ponytailAngle;
            ponytailTip.Angle = ponytailAngle * 0.55 + 4.5 * Math.Sin(2 * p - 2.1) * run;
        }
    }

    private void SolveFarArmIK(Point shoulder, Point wrist)
    {
        double dx = wrist.X - shoulder.X, dy = wrist.Y - shoulder.Y;
        double minD = Math.Abs(FarUpperArmLength - FarForearmLength) + 1.0;
        double maxD = FarUpperArmLength + FarForearmLength - 0.6;
        double d = Math.Clamp(Math.Sqrt(dx * dx + dy * dy), minD, maxD);

        double baseAngle = Math.Atan2(dy, dx);
        double cosBeta = Math.Clamp(
            (FarUpperArmLength * FarUpperArmLength + d * d - FarForearmLength * FarForearmLength) / (2 * FarUpperArmLength * d),
            -1, 1);
        double beta = Math.Acos(cosBeta);
        // Subtracting beta bends the elbow naturally downward/behind beneath the shoulder-to-pole line.
        double theta1 = baseAngle - beta;

        double elbowX = shoulder.X + FarUpperArmLength * Math.Cos(theta1);
        double elbowY = shoulder.Y + FarUpperArmLength * Math.Sin(theta1);
        double theta2 = Math.Atan2(wrist.Y - elbowY, wrist.X - elbowX);

        // Limbs are authored along +Y, so rotate by (theta - pi/2) to align with vector angle theta.
        farShoulderPos.X = shoulder.X;
        farShoulderPos.Y = shoulder.Y;
        farShoulderRot.Angle = (theta1 - Math.PI / 2) * (180 / Math.PI);

        farElbowPos.X = elbowX;
        farElbowPos.Y = elbowY;
        farElbowRot.Angle = (theta2 - Math.PI / 2) * (180 / Math.PI);

        farHandPos.X = wrist.X;
        farHandPos.Y = wrist.Y;
        farFingersPos.X = PoleCenterX;
        farFingersPos.Y = wrist.Y;
    }

    private static Point TorsoPoint(double localX, double localY, double leanDeg, double pelvisY)
    {
        double rad = leanDeg * (Math.PI / 180);
        double c = Math.Cos(rad), s = Math.Sin(rad);
        return new Point(HipX + localX * c - localY * s, HipY + pelvisY + localX * s + localY * c);
    }

    private static (double maxY, double midX, double minX, double maxX) FootExtents(double thighDeg, double kneeDeg, double ankleDeg)
    {
        double t = thighDeg * (Math.PI / 180);
        double k = (thighDeg + kneeDeg) * (Math.PI / 180);
        double f = (thighDeg + kneeDeg + ankleDeg) * (Math.PI / 180);

        // Downward vector (0, L) rotated clockwise by angle a -> (-L sin a, L cos a).
        double kneeX = HipX - ThighLength * Math.Sin(t);
        double kneeY = HipY + ThighLength * Math.Cos(t);
        double ankleX = kneeX - ShinLength * Math.Sin(k);
        double ankleY = kneeY + ShinLength * Math.Cos(k);

        double cf = Math.Cos(f), sf = Math.Sin(f);
        // Check heel, midfoot, and ball of the running shoe for accurate ground contact and track alignment.
        double y1 = ankleY + (-5.5) * sf + 7.6 * cf;
        double y2 = ankleY + 4.0 * sf + 7.6 * cf;
        double y3 = ankleY + 12.8 * sf + 7.4 * cf;
        double heelX = ankleX + (-6.8) * cf - 7.2 * sf;
        double toeX = ankleX + 16.8 * cf - 6.2 * sf;
        double midX = ankleX + 4.0 * cf - 7.6 * sf;
        return (Math.Max(y1, Math.Max(y2, y3)), midX, Math.Min(heelX, toeX), Math.Max(heelX, toeX));
    }

    // Periodic Catmull-Rom spline through 8 evenly spaced gait keyframes for smooth C1 motion.
    private static double EvalPeriodic(double[] keys, double phase)
    {
        int n = keys.Length;
        double norm = ((phase % (2 * Math.PI)) + 2 * Math.PI) % (2 * Math.PI) / (2 * Math.PI) * n;
        int i1 = (int)Math.Floor(norm) % n;
        double t = norm - Math.Floor(norm);
        double p0 = keys[(i1 - 1 + n) % n];
        double p1 = keys[i1];
        double p2 = keys[(i1 + 1) % n];
        double p3 = keys[(i1 + 2) % n];
        double t2 = t * t, t3 = t2 * t;
        return 0.5 * (
            (2 * p1) +
            (-p0 + p2) * t +
            (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 +
            (-p0 + 3 * p1 - 3 * p2 + p3) * t3);
    }

    private static double Lerp(double a, double b, double t) => a + (b - a) * t;

    // -------------------------------------------------------------------------
    // Sculpted anatomical vector builders
    // -------------------------------------------------------------------------

    private Canvas BuildLeg(RotateTransform hip, RotateTransform knee, RotateTransform ankle,
        Brush pants, Brush skin, Brush shoe, Brush sole, Color stripeColor, bool isFar)
    {
        double ky = HipY + ThighLength;
        double ay = ky + ShinLength;

        var thigh = new Canvas { RenderTransform = hip };
        if (girl)
        {
            // Sculpted legging thigh: fuller glute/quad, tapering smoothly into the knee.
            AddPath(thigh,
                $"M {HipX - 8.5},{HipY - 1} C {HipX - 10.2},{HipY + 14} {HipX - 7.8},{HipY + 32} {HipX - 5.8},{ky + 1} " +
                $"A 5.8,5.8 0 0 0 {HipX + 5.8},{ky + 1} " +
                $"C {HipX + 8.6},{HipY + 28} {HipX + 10.2},{HipY + 12} {HipX + 8.5},{HipY - 1} " +
                $"A 8.5,8.5 0 0 0 {HipX - 8.5},{HipY - 1} Z",
                pants);
            if (!isFar)
                AddStroke(thigh, $"M {HipX + 1.5},{HipY + 6} Q {HipX + 1.8},{HipY + 24} {HipX + 0.5},{ky - 3}",
                    Solid(Color.FromArgb(0x28, 0xFF, 0xFF, 0xFF)), 1.0);
        }
        else
        {
            // Bare sculpted lower thigh/quad + knee, overlapped cleanly by tailored trail shorts.
            AddPath(thigh,
                $"M {HipX - 7.4},{HipY + 22} C {HipX - 7.0},{HipY + 32} {HipX - 5.9},{ky - 2} {HipX - 5.6},{ky + 1} " +
                $"A 5.7,5.7 0 0 0 {HipX + 5.7},{ky + 1} " +
                $"C {HipX + 7.2},{HipY + 33} {HipX + 8.2},{HipY + 26} {HipX + 7.8},{HipY + 22} Z",
                skin);
            // Soft cast shadow on bare skin right beneath the shorts cuff.
            AddPath(thigh, $"M {HipX - 7.5},{HipY + 27.5} Q {HipX},{HipY + 29.5} {HipX + 7.8},{HipY + 27.5} L {HipX + 7.6},{HipY + 31.5} Q {HipX},{HipY + 33} {HipX - 7.2},{HipY + 31.5} Z",
                Solid(Color.FromArgb(0x30, 0x3A, 0x20, 0x10)));
            // Tailored khaki trail shorts with slight athletic drape and hem stitching.
            AddPath(thigh,
                $"M {HipX - 9.2},{HipY - 2} C {HipX - 11.0},{HipY + 10} {HipX - 10.2},{HipY + 21} {HipX - 9.2},{HipY + 28.5} " +
                $"Q {HipX},{HipY + 30.2} {HipX + 9.4},{HipY + 28.2} " +
                $"C {HipX + 10.5},{HipY + 19} {HipX + 10.8},{HipY + 9} {HipX + 9.2},{HipY - 2} " +
                $"A 9.2,8.5 0 0 0 {HipX - 9.2},{HipY - 2} Z",
                pants);
            AddStroke(thigh, $"M {HipX - 8.6},{HipY + 25.8} Q {HipX},{HipY + 27.4} {HipX + 8.8},{HipY + 25.6}",
                Solid(Color.FromArgb(0x38, 0x2B, 0x20, 0x14)), 1.0);
        }

        // Sculpted shin / calf: patella cap, gastrocnemius calf curve, sleek Achilles taper.
        var shin = new Canvas { RenderTransform = knee };
        Brush shinFill = girl ? pants : skin;
        AddPath(shin,
            $"M {HipX - 5.5},{ky} C {HipX - 6.0},{ky + 6} {HipX - 7.2},{ky + 12} {HipX - 6.6},{ky + 18.5} " +
            $"C {HipX - 5.8},{ky + 26} {HipX - 3.6},{ky + 33} {HipX - 3.3},{ay + 1} " +
            $"L {HipX + 3.6},{ay + 1} " +
            $"C {HipX + 4.3},{ky + 29} {HipX + 5.6},{ky + 15} {HipX + 5.7},{ky} " +
            $"A 5.6,5.6 0 0 0 {HipX - 5.5},{ky} Z",
            shinFill);

        // Low athletic ankle sock peeking cleanly above the shoe collar.
        Brush sock = isFar
            ? Linear(Color.FromRgb(0xC2, 0xC8, 0xD0), Color.FromRgb(0xA4, 0xAC, 0xB6), Color.FromRgb(0x8B, 0x93, 0x9D), 165)
            : Linear(Color.FromRgb(0xF2, 0xF5, 0xF8), Color.FromRgb(0xDC, 0xE1, 0xE8), Color.FromRgb(0xB8, 0xC0, 0xCA), 165);
        AddPath(shin,
            $"M {HipX - 3.6},{ay - 5.5} Q {HipX},{ay - 4.4} {HipX + 3.8},{ay - 5.5} " +
            $"L {HipX + 4.1},{ay + 2} L {HipX - 3.8},{ay + 2} Z",
            sock);

        // Articulated modern running shoe (pivots at ankle for heel-strike & toe-off!).
        var foot = new Canvas { RenderTransform = ankle };
        // Upper breathable mesh silhouette (heel counter, arched instep, rounded toe box).
        AddPath(foot,
            $"M {HipX - 5.2},{ay - 0.8} C {HipX - 7.2},{ay + 0.5} {HipX - 7.6},{ay + 4.2} {HipX - 6.5},{ay + 5.4} " +
            $"L {HipX + 16.0},{ay + 5.4} C {HipX + 17.5},{ay + 4.5} {HipX + 16.8},{ay + 2.4} {HipX + 13.8},{ay + 1.8} " +
            $"C {HipX + 10.2},{ay + 1.2} {HipX + 7.2},{ay - 0.6} {HipX + 4.5},{ay - 1.5} " +
            $"C {HipX + 2.5},{ay - 0.4} {HipX - 2.2},{ay - 0.2} {HipX - 5.2},{ay - 0.8} Z",
            shoe);
        // Subtle reinforced toe cap & athletic side chevron.
        AddPath(foot,
            $"M {HipX + 11.4},{ay + 1.6} C {HipX + 14.5},{ay + 2.0} {HipX + 17.1},{ay + 3.4} {HipX + 16.0},{ay + 5.3} " +
            $"L {HipX + 10.8},{ay + 5.3} C {HipX + 11.5},{ay + 3.8} {HipX + 11.6},{ay + 2.5} {HipX + 11.4},{ay + 1.6} Z",
            Solid(Color.FromArgb(isFar ? (byte)0x26 : (byte)0x38, 0xFF, 0xFF, 0xFF)));
        AddStroke(foot, $"M {HipX - 3.2},{ay + 3.6} Q {HipX + 2.8},{ay + 3.2} {HipX + 9.2},{ay + 1.8}",
            Solid(Color.FromArgb(isFar ? (byte)0x90 : (byte)0xD8, stripeColor.R, stripeColor.G, stripeColor.B)), 1.5);
        // Subtle laces across the instep.
        if (!isFar)
        {
            Brush lace = Solid(Color.FromArgb(0xDC, 0xF5, 0xF7, 0xFA));
            AddStroke(foot, $"M {HipX + 4.6},{ay - 0.8} L {HipX + 6.4},{ay - 0.1}", lace, 1.1);
            AddStroke(foot, $"M {HipX + 6.8},{ay + 0.1} L {HipX + 8.6},{ay + 0.8}", lace, 1.1);
            AddStroke(foot, $"M {HipX + 9.0},{ay + 0.9} L {HipX + 10.6},{ay + 1.5}", lace, 1.1);
        }
        // Cushioned white EVA midsole (thicker at heel, subtle rocker curve at forefoot).
        Brush midsole = isFar
            ? Linear(Color.FromRgb(0xC6, 0xCC, 0xD3), Color.FromRgb(0xAA, 0xB2, 0xBC), Color.FromRgb(0x90, 0x98, 0xA2), 90)
            : Linear(Color.FromRgb(0xFA, 0xFB, 0xFD), Color.FromRgb(0xE3, 0xE8, 0xEE), Color.FromRgb(0xC7, 0xCF, 0xD8), 90);
        AddPath(foot,
            $"M {HipX - 6.8},{ay + 4.8} L {HipX + 16.2},{ay + 4.9} " +
            $"C {HipX + 17.4},{ay + 5.2} {HipX + 17.2},{ay + 6.5} {HipX + 15.2},{ay + 6.9} " +
            $"L {HipX - 6.0},{ay + 7.1} C {HipX - 7.4},{ay + 6.8} {HipX - 7.4},{ay + 5.4} {HipX - 6.8},{ay + 4.8} Z",
            midsole);
        // Grippy rubber outsole.
        AddPath(foot,
            $"M {HipX - 6.2},{ay + 6.7} L {HipX + 14.8},{ay + 6.6} " +
            $"C {HipX + 16.2},{ay + 6.5} {HipX + 16.5},{ay + 7.2} {HipX + 14.6},{ay + 7.6} " +
            $"L {HipX - 5.8},{ay + 7.7} C {HipX - 6.8},{ay + 7.6} {HipX - 6.8},{ay + 6.9} {HipX - 6.2},{ay + 6.7} Z",
            sole);

        shin.Children.Add(foot);
        thigh.Children.Add(shin);
        return thigh;
    }

    private Canvas BuildTorsoGroup(Brush top, Brush topShade, Brush topDeep, Brush topLight,
        Brush skin, Brush skinShade, Brush packFill, Brush packShade, Brush accent, Color accentColor)
    {
        var group = new Canvas { RenderTransform = torsoLean };

        // Ergonomic trail daypack with subtle secondary bounce behind the upper back.
        var pack = new Canvas { RenderTransform = packBounce };
        // Top haul loop.
        AddStroke(pack, "M 378.5,147 C 378,142.5 383.5,142.5 384,147", Solid(Color.FromRgb(0x3D, 0x3D, 0x42)), 1.8);
        // Main contoured daypack body.
        AddPath(pack, "M 386,147 C 378,146.5 373.5,151 373.2,159 L 372.5,177 C 372.4,183.5 377,187 385,186.5 L 390,185 L 391,148 Z", packFill);
        // Side mesh pocket + front zippered pouch.
        AddPath(pack, "M 373.2,166.5 C 369.8,167.5 369.5,174 370.4,180.5 C 371.2,184 374.5,185.5 379.5,185 L 380,166.5 Z", packShade);
        // Top flap seam, zipper highlight, and matte buckle.
        AddStroke(pack, "M 373.5,156.5 Q 380,158.2 387.5,156", Solid(Color.FromArgb(0x48, 0x1E, 0x16, 0x10)), 1.3);
        AddStroke(pack, "M 374.5,154.8 Q 380,156.2 386.5,154.5", Solid(Color.FromArgb(0x3C, 0xFF, 0xFF, 0xFF)), 0.9);
        Place(pack, new Rectangle
        {
            Width = 3.8, Height = 5.4, RadiusX = 1.0, RadiusY = 1.0,
            Fill = Linear(Color.FromRgb(0x52, 0x56, 0x5C), Color.FromRgb(0x2F, 0x32, 0x37), Color.FromRgb(0x1E, 0x20, 0x24), 90)
        }, 377.5, 154.2);
        group.Children.Add(pack);

        // Upper body container receives subtle idle breathing lift.
        var upper = new Canvas { RenderTransform = breathShift };
        group.Children.Add(upper);

        // Neck & head sub-rig anchored at neck base (400, 137); drawn before collar rim so the neck sits naturally inside the shirt.
        var headRig = BuildHeadRig(skin, skinShade, accent, accentColor);
        Canvas.SetLeft(headRig, 400);
        Canvas.SetTop(headRig, 137);
        upper.Children.Add(headRig);

        // Anatomically sculpted side-profile torso (upper back, chest contour, tapered waist, draped shirt hem).
        string torsoPath = girl
            ? "M 392.5,137.5 C 387.5,141 384.8,149 385.5,158.5 C 386.2,167.5 387.5,174 385.6,184.5 " +
              "C 385.2,187 386.5,189.2 390,190.2 Q 396.5,191.6 403.5,189.5 " +
              "C 405.8,188.6 406.5,186.2 405.2,182.5 C 403.6,177 403.2,171.5 405.4,164.5 " +
              "C 408.8,157.5 409.6,151 406.8,144.2 C 405.2,140.2 403.2,137.8 400.2,136.8 Z"
            : "M 391.5,137 C 386.2,141 383.8,149.5 384.6,160 C 385.4,170 385.5,177.5 384.8,186.5 " +
              "C 384.6,189 386.2,191 390,191.8 Q 397,193 404.5,190.8 " +
              "C 407,189.8 407.4,187.2 406.4,183 C 405.4,176.5 405.6,169 407.8,160.5 " +
              "C 409.5,153.5 409.5,146.5 406.8,141.5 C 405,138.2 402.8,136.8 399.8,136.2 Z";
        AddPath(upper, torsoPath, top);

        // Subtle fabric drape fold & shirt hem stitch for clothing realism.
        AddStroke(upper, "M 389,173.5 Q 395,176.5 402,174.5", Solid(Color.FromArgb(0x28, 0x0B, 0x1D, 0x26)), 1.5);
        AddStroke(upper, "M 387.5,187.5 Q 396,189.4 404.2,187.2", Solid(Color.FromArgb(0x36, 0x0A, 0x1A, 0x22)), 1.0);
        // Crew-neck ribbed collar wrapping cleanly around the base of the neck.
        AddPath(upper, "M 392.8,136.6 Q 399.5,142.8 405.6,139.0 L 404.2,136.4 Q 399.2,139.8 394.4,135.0 Z", topShade);
        // Sun-kissed front chest rim highlight.
        AddStroke(upper, girl
            ? "M 405.8,146.5 C 407.8,151.5 407.4,156.5 404.5,163"
            : "M 406.2,144 C 408.2,150.5 407.8,157.5 405.8,164",
            Solid(Color.FromArgb(0x36, 0xFF, 0xFF, 0xFF)), 1.8);

        // Curved padded backpack shoulder strap wrapping over the shoulder and cleanly into the pack base.
        AddPath(upper,
            "M 390.5,138.2 C 395.5,137.2 400.0,140.5 399.3,148.5 C 398.2,159.5 392.8,171.8 385.6,181.2 " +
            "L 384.6,177.2 C 390.4,168.5 394.8,157.5 395.6,148.2 C 396.0,142.5 393.4,140.4 389.2,140.8 Z",
            packShade);
        AddStroke(upper, "M 397.6,146.5 C 396.5,156.5 391.8,168.5 385.8,177.8",
            Solid(Color.FromArgb(0x36, 0xFF, 0xF4, 0xD8)), 0.85);

        return group;
    }

    private Canvas BuildHeadRig(Brush skin, Brush skinShade, Brush accent, Color accentColor)
    {
        var rig = new Canvas { RenderTransform = headTilt };

        Brush hairFill = girl
            ? Linear(Color.FromRgb(0x52, 0x36, 0x29), Color.FromRgb(0x36, 0x22, 0x1A), Color.FromRgb(0x21, 0x13, 0x0E), 135)
            : Linear(Color.FromRgb(0x42, 0x2E, 0x24), Color.FromRgb(0x2B, 0x1D, 0x17), Color.FromRgb(0x1B, 0x11, 0x0D), 135);
        Brush hairShine = Solid(Color.FromArgb(0x52, 0x9C, 0x72, 0x5B));

        // Girl's layered flowing ponytail (seamless 2-stage S-curve with spring sway).
        if (girl)
        {
            var tailRoot = new Canvas { RenderTransform = ponytailRoot };
            // Smooth upper ponytail arch tapering into the pivot at (-15.5, -21.0).
            AddPath(tailRoot,
                "M -6.5,-26.8 C -11.8,-28.2 -17.2,-25.6 -19.2,-20.6 C -16.8,-17.8 -12.4,-19.0 -7.0,-22.0 Z",
                hairFill);
            var tailTip = new Canvas { RenderTransform = ponytailTip };
            // Flowing silky lower tail overlapping smoothly at (-15.5, -21.0) so no notch appears at any sway angle.
            AddPath(tailTip,
                "M -13.2,-23.2 C -19.6,-23.4 -26.8,-17.2 -28.0,-6.8 C -23.6,-9.8 -20.0,-13.4 -16.2,-16.8 " +
                "C -14.2,-18.6 -12.6,-20.8 -13.2,-23.2 Z",
                hairFill);
            AddPath(tailTip,
                "M -15.8,-19.4 C -21.5,-16.5 -24.6,-11.0 -23.8,-5.2 C -21.0,-9.2 -18.6,-12.8 -14.8,-16.2 Z",
                Solid(Color.FromArgb(0x42, 0x16, 0x0C, 0x08)));
            AddStroke(tailTip, "M -15.2,-21.4 C -20.8,-19.0 -24.6,-14.2 -26.0,-8.8", hairShine, 1.15);
            tailRoot.Children.Add(tailTip);
            AddStroke(tailRoot, "M -9.2,-25.4 C -13.2,-25.6 -16.2,-24.0 -17.8,-21.4", hairShine, 1.15);
            // Elastic hair tie wrapping cleanly at the base of the ponytail.
            AddPath(tailRoot, "M -8.4,-27.4 C -6.2,-26.6 -5.5,-23.4 -7.2,-21.8 C -9.2,-22.4 -9.8,-25.8 -8.4,-27.4 Z", accent);
            rig.Children.Add(tailRoot);
        }

        // Anatomical tapered neck extending down into the shirt neckline with soft under-jaw shading.
        AddPath(rig,
            "M -4.5,3.8 C -4.6,-2.5 -4.8,-7.8 -4.4,-12.2 L 4.0,-10.8 C 3.8,-6.2 3.8,-1.2 4.3,3.6 Q 0,5.2 -4.5,3.8 Z",
            skin);
        AddPath(rig,
            "M -4.4,-12.2 L 4.0,-10.8 C 3.8,-8.4 2.0,-6.6 -1.6,-6.2 C -3.6,-6.0 -4.5,-7.5 -4.4,-12.2 Z",
            Solid(Color.FromArgb(0x34, 0x7A, 0x45, 0x2C)));
        AddStroke(rig, "M -1.8,-9.2 Q 0.0,-4.5 1.9,0.8", Solid(Color.FromArgb(0x20, 0x8C, 0x52, 0x36)), 1.2);

        // Sculpted realistic side-profile head: sloped forehead, brow ridge, concave nasal bridge,
        // contoured soft nose tip, philtrum, sculpted upper & lower lips, mentolabial fold, defined chin & jaw.
        Brush faceSkin = Linear(Color.FromRgb(0xF8, 0xCE, 0xAF), Color.FromRgb(0xE9, 0xB1, 0x8F), Color.FromRgb(0xCB, 0x90, 0x6E), 152);
        string headPath = girl
            ? "M 0,-36.8 C 6.8,-36.8 11.4,-33.0 12.1,-27.5 C 12.5,-25.6 12.4,-24.2 11.9,-23.2 " +
              "L 14.6,-19.0 C 15.1,-18.0 14.5,-16.9 13.2,-16.7 L 12.2,-16.5 " +
              "C 12.4,-15.5 13.5,-14.9 13.7,-14.3 C 13.7,-13.7 12.9,-13.4 12.1,-13.3 " +
              "C 13.1,-13.0 13.2,-12.1 12.2,-11.6 C 11.6,-11.2 11.7,-10.6 12.2,-10.0 " +
              "C 12.4,-8.8 11.1,-7.9 9.0,-8.0 C 5.6,-8.1 2.0,-8.8 -0.8,-10.4 " +
              "C -4.8,-12.4 -8.8,-16.6 -9.6,-22.5 C -10.2,-28.6 -6.8,-36.8 0,-36.8 Z"
            : "M 0,-37.0 C 7.0,-37.0 11.6,-33.0 12.4,-27.4 C 12.9,-25.4 12.8,-24.0 12.1,-23.0 " +
              "L 15.1,-18.8 C 15.6,-17.7 14.9,-16.6 13.4,-16.5 L 12.3,-16.3 " +
              "C 12.6,-15.4 13.6,-14.8 13.8,-14.2 C 13.8,-13.6 13.0,-13.3 12.2,-13.2 " +
              "C 13.2,-12.9 13.3,-12.0 12.3,-11.5 C 11.7,-11.1 11.8,-10.4 12.5,-9.7 " +
              "C 12.8,-8.4 11.5,-7.4 9.2,-7.5 C 5.5,-7.6 1.6,-8.4 -1.2,-10.3 " +
              "C -5.0,-12.4 -9.0,-16.6 -9.8,-22.6 C -10.4,-28.8 -7.0,-37.0 0,-37.0 Z";
        AddPath(rig, headPath, faceSkin);

        // Soft cheek warmth, subtle orbital socket shading, and delicate nose-bridge light.
        Place(rig, new Ellipse
        {
            Width = 7.4, Height = 5.0,
            Fill = Radial(Color.FromArgb(girl ? (byte)0x38 : (byte)0x24, 0xDF, 0x6E, 0x5E), Color.FromArgb(0x00, 0xDF, 0x6E, 0x5E), new Point(0.5, 0.5))
        }, 5.2, -19.2);
        Place(rig, new Ellipse
        {
            Width = 6.2, Height = 4.6,
            Fill = Radial(Color.FromArgb(0x24, 0x8E, 0x56, 0x3A), Color.FromArgb(0x00, 0x8E, 0x56, 0x3A), new Point(0.5, 0.5))
        }, 5.6, -23.8);
        AddStroke(rig, "M 12.1,-22.4 L 14.2,-19.0", Solid(Color.FromArgb(0x46, 0xFF, 0xF2, 0xE4)), 0.85);
        // Delicate nostril crease.
        AddStroke(rig, "M 11.9,-17.3 Q 12.6,-16.8 13.2,-17.2", Solid(Color.FromArgb(0x4E, 0x8A, 0x52, 0x38)), 0.75);
        // Soft natural lip tint & gentle friendly smile line.
        AddPath(rig, "M 10.5,-13.4 C 11.7,-14.3 13.1,-14.5 13.6,-14.1 C 13.2,-13.4 12.1,-13.2 10.5,-13.4 Z",
            Solid(Color.FromArgb(girl ? (byte)0x72 : (byte)0x44, 0xC4, 0x68, 0x5C)));
        AddPath(rig, "M 10.7,-13.2 C 11.9,-12.5 12.9,-12.4 13.1,-12.9 C 12.5,-13.3 11.5,-13.3 10.7,-13.2 Z",
            Solid(Color.FromArgb(girl ? (byte)0x5C : (byte)0x36, 0xC4, 0x68, 0x5C)));
        AddStroke(rig, "M 9.2,-13.8 Q 10.6,-13.0 12.4,-13.3", Solid(Color.FromArgb(0xA4, 0x8F, 0x4D, 0x3E)), 0.95);

        // Recessed side-profile almond eye looking naturally forward along the track, with blink transform.
        var eye = new Canvas { RenderTransform = eyeBlink };
        AddPath(eye, "M 6.2,-21.4 Q 8.7,-22.8 10.8,-21.4 Q 8.7,-20.1 6.2,-21.4 Z", Solid(Color.FromRgb(0xF8, 0xF9, 0xFB)));
        Color irisColor = girl ? Color.FromRgb(0x5A, 0x3A, 0x28) : Color.FromRgb(0x3B, 0x5B, 0x6E);
        Place(eye, new Ellipse { Width = 2.4, Height = 2.6, Fill = Solid(irisColor) }, 8.35, -22.7);
        Place(eye, new Ellipse { Width = 1.25, Height = 1.35, Fill = Solid(Color.FromRgb(0x16, 0x1A, 0x1F)) }, 9.0, -22.1);
        Place(eye, new Ellipse { Width = 0.75, Height = 0.75, Fill = Brushes.White }, 9.5, -22.3);
        AddStroke(eye, girl
            ? "M 5.9,-21.6 Q 8.7,-23.1 11.0,-21.3"
            : "M 6.1,-21.5 Q 8.7,-23.0 10.9,-21.4",
            Solid(Color.FromRgb(0x28, 0x1C, 0x17)), girl ? 1.05 : 0.95);
        AddStroke(eye, "M 6.8,-20.6 Q 8.7,-20.0 10.4,-20.7", Solid(Color.FromArgb(0x34, 0x8F, 0x56, 0x3C)), 0.65);
        rig.Children.Add(eye);
        // Subtle upper eyelid crease & sculpted eyebrow.
        AddStroke(rig, "M 6.4,-22.8 Q 8.8,-23.8 10.6,-22.6", Solid(Color.FromArgb(0x40, 0x8F, 0x56, 0x3C)), 0.7);
        AddPath(rig, girl
            ? "M 5.5,-24.6 Q 8.6,-26.0 11.7,-24.4 Q 8.7,-25.0 5.5,-24.6 Z"
            : "M 5.3,-24.5 Q 8.7,-25.8 11.9,-24.3 L 11.7,-23.6 Q 8.6,-24.8 5.4,-23.9 Z",
            hairFill);

        // Detailed ear seated naturally behind the jaw with outer helix and inner concha shadow.
        AddPath(rig, "M -1.2,-21.8 C -3.6,-22.2 -4.4,-19.8 -3.7,-17.3 C -3.1,-15.5 -1.5,-15.4 -0.5,-16.7 C 0.0,-17.8 0.0,-20.8 -1.2,-21.8 Z",
            faceSkin);
        AddStroke(rig, "M -1.6,-20.8 C -3.0,-20.5 -3.2,-18.2 -2.0,-16.8", Solid(Color.FromArgb(0x64, 0x9C, 0x64, 0x48)), 0.85);
        AddStroke(rig, "M -1.4,-19.4 Q -2.2,-18.5 -1.5,-17.6", Solid(Color.FromArgb(0x50, 0x8F, 0x57, 0x3C)), 0.75);

        // Hair & headwear.
        if (girl)
        {
            // Full layered hair crown, framing temple wave, and natural nape hair.
            AddPath(rig,
                "M -5.8,-11.5 C -11.4,-16.8 -12.6,-26.8 -8.2,-33.4 C -4.2,-38.8 5.8,-39.5 11.2,-34.2 " +
                "C 13.4,-31.8 13.8,-28.8 12.6,-26.5 C 9.2,-28.5 5.2,-29.2 1.8,-27.4 " +
                "C -1.0,-25.8 -2.2,-22.6 -2.2,-19.2 C -3.6,-19.5 -4.6,-17.8 -4.0,-15.2 " +
                "C -4.4,-13.4 -4.6,-12.2 -5.8,-11.5 Z",
                hairFill);
            // Soft wispy hair lock gently framing the temple in front of the ear.
            AddPath(rig, "M 1.0,-27.8 C -0.9,-24.8 -1.2,-20.8 -0.3,-17.4 C -0.5,-20.2 0.3,-23.6 2.0,-26.8 Z", hairFill);
            // Soft hair sheen curves along crown.
            AddStroke(rig, "M -5.8,-30.5 C -1.8,-35.2 4.8,-36.0 9.6,-32.6", hairShine, 1.4);
            AddStroke(rig, "M -7.6,-23.5 C -6.8,-28.0 -3.2,-31.2 1.2,-31.4", hairShine, 1.0);
            // Athletic headband curving cleanly around the cranium.
            AddPath(rig,
                "M -8.6,-25.4 C -5.5,-32.5 2.5,-37.4 10.6,-34.5 L 12.0,-32.2 C 4.2,-34.5 -3.4,-29.6 -6.2,-23.2 Z",
                accent);
            AddStroke(rig, "M -6.4,-25.8 C -3.4,-31.5 3.0,-35.4 10.2,-33.2",
                Solid(Color.FromArgb(0x45, 0xFF, 0xF0, 0xEC)), 0.9);
        }
        else
        {
            // Natural layered hair at nape and tapered sideburn peeking cleanly under the trail cap.
            AddPath(rig,
                "M -5.5,-11.6 C -9.8,-15.5 -11.0,-21.8 -10.0,-26.5 L 2.2,-27.2 C 0.0,-24.6 -1.0,-22.2 -1.0,-19.6 " +
                "C -2.6,-20.2 -3.8,-19.0 -3.6,-16.8 C -3.8,-14.6 -4.2,-12.8 -5.5,-11.6 Z",
                hairFill);
            // Tapered sideburn right in front of the ear.
            AddPath(rig, "M 0.8,-26.8 L -0.8,-26.8 L -0.4,-19.2 L 0.8,-20.4 Z", hairFill);
            // Soft visor shadow cast on the upper forehead.
            AddPath(rig, "M 2.5,-27.6 L 12.5,-26.2 L 12.3,-24.8 L 2.2,-26.2 Z",
                Solid(Color.FromArgb(0x36, 0x4E, 0x32, 0x1E)));
            // Structured curved trail cap with crown panels, seam, button, and shaded curved visor.
            Brush capCrown = Linear(Color.FromRgb(0xDE, 0xBC, 0x7A), Color.FromRgb(0xC2, 0x9C, 0x58), Color.FromRgb(0x96, 0x74, 0x3C), 125);
            Brush capVisor = Linear(Color.FromRgb(0xB8, 0x91, 0x4E), Color.FromRgb(0x8F, 0x6E, 0x37), Color.FromRgb(0x6E, 0x53, 0x27), 90);
            AddPath(rig,
                "M -10.8,-25.4 C -11.4,-34.2 -4.8,-40.2 3.2,-40.0 C 10.2,-39.8 14.5,-35.4 14.4,-29.2 " +
                "C 6.8,-27.4 -2.2,-26.0 -10.8,-25.4 Z",
                capCrown);
            // Cap panel seam & light sheen.
            AddStroke(rig, "M 1.2,-39.8 C 3.8,-36.0 5.4,-32.2 6.0,-28.0", Solid(Color.FromArgb(0x42, 0x5E, 0x44, 0x1E)), 1.0);
            AddStroke(rig, "M -5.8,-33.8 C -2.2,-37.4 3.2,-38.2 8.2,-36.6", Solid(Color.FromArgb(0x52, 0xFF, 0xF3, 0xD6)), 1.3);
            // Top cap button.
            Place(rig, new Ellipse { Width = 3.8, Height = 2.4, Fill = capVisor }, -0.8, -41.0);
            // Curved visor/bill extending cleanly over the brow with dark underside edge.
            AddPath(rig,
                "M 7.2,-30.2 C 13.8,-30.8 19.6,-29.8 23.0,-27.6 C 21.6,-25.8 14.8,-25.8 6.8,-27.4 Z",
                capVisor);
            AddStroke(rig, "M 10.5,-29.5 C 15.5,-29.6 19.4,-28.9 21.8,-27.6", Solid(Color.FromArgb(0x38, 0xFF, 0xEE, 0xC8)), 0.9);
            // Adjustable back strap peek.
            AddPath(rig, "M -10.8,-25.6 L -8.6,-25.4 L -8.4,-23.4 L -10.6,-23.8 Z", Solid(Color.FromRgb(0x6E, 0x53, 0x27)));
        }

        return rig;
    }

    private Canvas BuildNearArm(Brush top, Brush topShade, Brush topLight, Brush skin)
    {
        var anchor = new Canvas { RenderTransform = nearShoulderPos };
        var upper = new Canvas { RenderTransform = nearShoulderRot };
        anchor.Children.Add(upper);

        // Bare sculpted upper arm (bicep/tricep taper to rounded elbow joint).
        AddPath(upper,
            $"M -4.2,9 C -4.6,16 -4.0,22 -3.4,{UpperArmLength} " +
            $"A 3.5,3.5 0 0 0 3.5,{UpperArmLength} " +
            $"C 4.4,21 4.9,15 4.6,9 Z",
            skin);
        // Soft shadow under the shirt sleeve cuff.
        AddPath(upper, "M -4.4,12.2 Q 0,13.6 4.7,12.2 L 4.5,14.8 Q 0,16.0 -4.3,14.8 Z",
            Solid(Color.FromArgb(0x32, 0x6E, 0x3D, 0x24)));
        // Sculpted athletic short sleeve with deltoid shoulder cap and stitched hem.
        AddPath(upper,
            "M -5.8,0 C -6.4,5.5 -6.0,9.5 -5.4,13.0 Q 0,14.6 5.6,12.8 " +
            "C 6.2,9.2 6.4,4.8 5.8,0 A 5.8,5.6 0 0 0 -5.8,0 Z",
            top);
        AddStroke(upper, "M -5.0,11.2 Q 0,12.6 5.2,11.0", topShade, 1.0);
        AddStroke(upper, "M 3.6,-1.8 C 4.8,2.2 4.8,6.5 4.2,10.2",
            Solid(Color.FromArgb(0x38, 0xFF, 0xFF, 0xFF)), 1.3);

        // Sculpted forearm seamlessly unified into a relaxed runner's hand (zero wrist seam).
        var lower = new Canvas { RenderTransform = nearElbowRot };
        double wy = UpperArmLength + ForearmLength;
        AddPath(lower,
            $"M -3.5,{UpperArmLength} C -4.1,{UpperArmLength + 6} -3.6,{UpperArmLength + 15} -2.3,{wy} " +
            $"C -3.3,{wy + 2.6} -2.9,{wy + 6.8} -0.7,{wy + 9.0} " +
            $"C 1.4,{wy + 10.3} 4.0,{wy + 9.1} 4.4,{wy + 6.4} " +
            $"C 4.7,{wy + 4.2} 4.2,{wy + 2.3} 3.4,{wy + 1.0} " +
            $"C 2.9,{wy + 0.3} 2.6,{wy - 0.1} 2.4,{wy} " +
            $"C 3.7,{UpperArmLength + 14} 4.2,{UpperArmLength + 6} 3.5,{UpperArmLength} " +
            $"A 3.5,3.5 0 0 0 -3.5,{UpperArmLength} Z",
            skin);
        // Subtle curled finger crease & thumb contour.
        AddStroke(lower, $"M 2.3,{wy + 1.6} C 3.9,{wy + 3.0} 3.7,{wy + 5.4} 2.0,{wy + 6.2}",
            Solid(Color.FromArgb(0x4C, 0x9E, 0x65, 0x47)), 0.85);
        AddStroke(lower, $"M -0.4,{wy + 6.5} Q 1.1,{wy + 7.4} 2.6,{wy + 7.0}",
            Solid(Color.FromArgb(0x40, 0x9E, 0x65, 0x47)), 0.75);

        upper.Children.Add(lower);
        return anchor;
    }

    private Canvas BuildFarUpperArm(Brush topFar, Brush skinFar, Brush topDeep)
    {
        var anchor = new Canvas { RenderTransform = farShoulderPos };
        var rot = new Canvas { RenderTransform = farShoulderRot };
        anchor.Children.Add(rot);

        AddPath(rot,
            $"M -3.9,8 C -4.3,15 -3.8,20.5 -3.3,{FarUpperArmLength} " +
            $"A 3.4,3.4 0 0 0 3.4,{FarUpperArmLength} " +
            $"C 4.1,19.5 4.5,14 4.2,8 Z",
            skinFar);
        AddPath(rot,
            "M -5.2,0 C -5.6,4.8 -5.4,8.8 -4.8,12.0 Q 0,13.4 5.0,11.8 " +
            "C 5.4,8.6 5.6,4.6 5.2,0 A 5.2,5.0 0 0 0 -5.2,0 Z",
            topFar);
        AddStroke(rot, "M -4.5,10.6 Q 0,11.8 4.6,10.4", topDeep, 1.0);
        return anchor;
    }

    private Canvas BuildFarForearm(Brush skinFar)
    {
        var anchor = new Canvas { RenderTransform = farElbowPos };
        var rot = new Canvas { RenderTransform = farElbowRot };
        anchor.Children.Add(rot);

        AddPath(rot,
            $"M -3.4,0 C -3.9,6 -3.4,15 -2.3,{FarForearmLength} " +
            $"L 2.4,{FarForearmLength} C 3.6,14 4.0,6 3.4,0 A 3.4,3.4 0 0 0 -3.4,0 Z",
            skinFar);
        return anchor;
    }

    private Canvas BuildFarPalm(Brush skinFar)
    {
        var hand = new Canvas { RenderTransform = farHandPos };
        // Palm & thumb base behind the flagpole.
        AddPath(hand, "M -5.8,-4.5 C -4.2,-6.4 1.6,-5.8 3.6,-2.5 C 4.8,-0.4 4.2,3.4 1.8,5.0 C -1.4,6.4 -5.2,4.8 -6.2,1.5 Z", skinFar);
        return hand;
    }

    private Canvas BuildFarFingers(Brush skinNear, Brush skinFar)
    {
        var fingers = new Canvas { RenderTransform = farFingersPos, IsHitTestVisible = false };
        // Anatomically varied curled fingers (index, middle, ring, pinky) gripping cleanly across the wood pole.
        double[] widths = { 6.2, 6.7, 6.3, 5.5 };
        double[] heights = { 2.15, 2.25, 2.15, 1.95 };
        double[] offsets = { -4.1, -1.95, 0.25, 2.35 };
        Brush fingerGrad = Linear(Color.FromRgb(0xF0, 0xBF, 0x9E), Color.FromRgb(0xD8, 0x9F, 0x7D), Color.FromRgb(0xB4, 0x7B, 0x5B), 180);
        for (int i = 0; i < 4; i++)
        {
            Place(fingers, new Rectangle
            {
                Width = widths[i], Height = heights[i], RadiusX = 1.05, RadiusY = 1.05,
                Fill = fingerGrad,
                Stroke = Solid(Color.FromArgb(0x34, 0x6E, 0x3F, 0x26)),
                StrokeThickness = 0.4
            }, -widths[i] * 0.50, offsets[i]);
        }
        return fingers;
    }

    private static SolidColorBrush Solid(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    private static LinearGradientBrush Linear(Color a, Color b, Color c, double angle)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 0),
            RelativeTransform = new RotateTransform(angle, 0.5, 0.5),
            GradientStops = new GradientStopCollection
            {
                new GradientStop(a, 0.0),
                new GradientStop(b, 0.52),
                new GradientStop(c, 1.0)
            }
        };
        brush.Freeze();
        return brush;
    }

    private static RadialGradientBrush Radial(Color inner, Color outer, Point origin)
    {
        var brush = new RadialGradientBrush(inner, outer) { GradientOrigin = origin };
        brush.Freeze();
        return brush;
    }

    private static Color Lighten(Color c, double amount) => Color.FromRgb(
        (byte)Math.Min(255, c.R + (255 - c.R) * amount),
        (byte)Math.Min(255, c.G + (255 - c.G) * amount),
        (byte)Math.Min(255, c.B + (255 - c.B) * amount));

    private static Color Darken(Color c, double amount) => Color.FromRgb(
        (byte)(c.R * (1 - amount)),
        (byte)(c.G * (1 - amount)),
        (byte)(c.B * (1 - amount)));

    private static void Place(Canvas canvas, UIElement element, double x, double y)
    {
        Canvas.SetLeft(element, x);
        Canvas.SetTop(element, y);
        canvas.Children.Add(element);
    }

    private static void AddPath(Canvas canvas, string data, Brush fill)
    {
        var geometry = Geometry.Parse(data);
        geometry.Freeze();
        canvas.Children.Add(new Path { Data = geometry, Fill = fill });
    }

    private static void AddStroke(Canvas canvas, string data, Brush stroke, double thickness)
    {
        var geometry = Geometry.Parse(data);
        geometry.Freeze();
        canvas.Children.Add(new Path
        {
            Data = geometry,
            Stroke = stroke,
            StrokeThickness = thickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        });
    }
}
