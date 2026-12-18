using System;

namespace Modularis.Revit.Mcp.Core.Geometry;

/// <summary>A 3D vector in Revit internal units (feet). Mirrors the few XYZ operations the matching needs.</summary>
public readonly struct Vec3
{
    public Vec3(double x, double y, double z) { X = x; Y = y; Z = z; }

    public double X { get; }
    public double Y { get; }
    public double Z { get; }

    public static Vec3 operator +(Vec3 a, Vec3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vec3 operator -(Vec3 a, Vec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vec3 operator *(Vec3 a, double s) => new(a.X * s, a.Y * s, a.Z * s);
    public static Vec3 operator /(Vec3 a, double s) => new(a.X / s, a.Y / s, a.Z / s);

    public double Dot(Vec3 other) => X * other.X + Y * other.Y + Z * other.Z;
    public Vec3 Cross(Vec3 other) => new(Y * other.Z - Z * other.Y, Z * other.X - X * other.Z, X * other.Y - Y * other.X);
    public double Length => Math.Sqrt(Dot(this));

    public override string ToString() => $"({X:0.###}, {Y:0.###}, {Z:0.###})";
}
