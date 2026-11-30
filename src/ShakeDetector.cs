using System;
using System.Drawing;

namespace MilkFrog
{
    internal sealed class ShakeDetector
    {
        private struct Sample { public double X, Y; public long Time; }
        private readonly Sample[] points = new Sample[64];
        private int first, count;
        private const int WindowMs = 540;

        internal void Reset() { first = count = 0; }

        internal bool Add(Point point, long now, double dpiScale)
        {
            while (count > 0 && now - points[first].Time > WindowMs)
            {
                first = (first + 1) % points.Length;
                count--;
            }
            if (count > 0)
            {
                Sample previous = points[(first + count - 1) % points.Length];
                if (point.X == previous.X && point.Y == previous.Y) return false;
                // Reject a desktop switch, remote pointer warp, or a long pause.
                if (now - previous.Time > 170 || Math.Max(Math.Abs(point.X - previous.X),
                    Math.Abs(point.Y - previous.Y)) > 850 * dpiScale) Reset();
            }
            if (count == points.Length)
            {
                first = (first + 1) % points.Length;
                count--;
            }
            points[(first + count) % points.Length] = new Sample { X = point.X, Y = point.Y, Time = now };
            count++;
            if (count < 5) return false;
            // A shake retraces an axis. Moving among several nearby targets often
            // produces alternating X values while tracing a triangle or a loop.
            double cx = 0, cy = 0, xx = 0, xy = 0, yy = 0;
            for (int i = 0; i < count; i++)
            {
                Sample p = points[(first + i) % points.Length];
                cx += p.X; cy += p.Y;
            }
            cx /= count; cy /= count;
            for (int i = 0; i < count; i++)
            {
                Sample p = points[(first + i) % points.Length];
                double x = p.X - cx, y = p.Y - cy;
                xx += x * x; xy += x * y; yy += y * y;
            }
            double spread = xx + yy;
            double difference = Math.Sqrt((xx - yy) * (xx - yy) + 4 * xy * xy);
            if (spread <= 0 || spread - difference > .22 * (spread + difference)) return false;
            double angle = .5 * Math.Atan2(2 * xy, xx - yy);
            return IsShake(Math.Cos(angle), Math.Sin(angle), dpiScale);
        }

        private bool IsShake(double axisX, double axisY, double dpiScale)
        {
            double start = points[first].X * axisX + points[first].Y * axisY;
            double turn = start, extreme = start, travel = 0;
            int direction = 0, legs = 0;
            long lastTurn = 0;
            double minimumLeg = 28 * dpiScale;
            for (int i = 1; i < count; i++)
            {
                Sample sample = points[(first + i) % points.Length];
                double v = sample.X * axisX + sample.Y * axisY;
                if (direction == 0)
                {
                    if (Math.Abs(v - start) < minimumLeg) continue;
                    direction = Math.Sign(v - start);
                    extreme = v;
                    legs++;
                }
                else if ((v - extreme) * direction >= 0) extreme = v;
                else if ((extreme - v) * direction >= minimumLeg)
                {
                    travel += Math.Abs(extreme - turn);
                    turn = extreme;
                    extreme = v;
                    direction = -direction;
                    legs++;
                    lastTurn = sample.Time;
                }
            }
            travel += Math.Abs(extreme - turn);
            long latest = points[(first + count - 1) % points.Length].Time;
            long elapsed = latest - points[first].Time;
            return legs >= 4 && latest - lastTurn <= 135 && travel >= 185 * dpiScale && travel >= elapsed * .44 * dpiScale
                && Math.Abs(extreme - start) <= travel * .5;
        }
    }
}
