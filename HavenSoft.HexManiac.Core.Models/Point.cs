using System;

namespace HavenSoft.HexManiac.Core.Models;

public struct Point : IEquatable<Point>
{
	public static Point Zero { get; } = new Point(0, 0);

	public int X { get; }

	public int Y { get; }

	public Point(int x, int y)
	{
		X = x;
		Y = y;
	}

	public void Deconstruct(out int x, out int y)
	{
		int x2 = X;
		int y2 = Y;
		x = x2;
		y = y2;
	}

	public bool Equals(Point that)
	{
		if (X == that.X)
		{
			return Y == that.Y;
		}
		return false;
	}

	public override bool Equals(object obj)
	{
		if (obj is Point that)
		{
			return Equals(that);
		}
		return false;
	}

	public override int GetHashCode()
	{
		return X * 101 + Y * 37;
	}

	public static Point operator *(Point a, int num)
	{
		return new Point(a.X * num, a.Y * num);
	}

	public static Point operator +(Point a, Point b)
	{
		return new Point(a.X + b.X, a.Y + b.Y);
	}

	public static Point operator -(Point a)
	{
		return new Point(-a.X, -a.Y);
	}

	public static Point operator -(Point a, Point b)
	{
		return new Point(a.X - b.X, a.Y - b.Y);
	}

	public static bool operator ==(Point a, Point b)
	{
		return a.Equals(b);
	}

	public static bool operator !=(Point a, Point b)
	{
		return !a.Equals(b);
	}

	public override string ToString()
	{
		return $"({X}, {Y})";
	}
}
