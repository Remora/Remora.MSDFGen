//
//  SPDX-FileName: MSDF.cs
//  SPDX-FileCopyrightText: Copyright (c) Jarl Gullberg
//  SPDX-License-Identifier: MIT
//

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using Remora.MSDFGen.Extensions;
using Remora.MSDFGen.Graphics;
using Remora.MSDFGen.Utility;
using System.Threading.Tasks;

namespace Remora.MSDFGen;

/// <summary>
/// Defines functions for calculated multichannel signed distance fields.
/// </summary>
public static class MSDF
{
    /// <summary>
    /// Generates a multichannel signed distance field for the given shape.
    /// </summary>
    /// <param name="output">The pixmap where the resulting signed distance field is generated.</param>
    /// <param name="shape">The shape to generate the field for.</param>
    /// <param name="range">
    /// The width of the range around the shape between the minimum and maximum representable signed distance.
    /// </param>
    /// <param name="scale">The scale used to convert shape units to distance field pixels.</param>
    /// <param name="translate">The translation of the shape in shape units.</param>
    public static void GenerateMSDF
    (
        Pixmap<Color3> output,
        Shape shape,
        double range,
        Vector2 scale,
        Vector2 translate
    ) => GenerateMSDF
    (
        output,
        c => c,
        shape,
        new Rectangle(0, 0, output.Width, output.Height),
        range,
        scale,
        translate
    );

    /// <summary>
    /// Generates a multichannel signed distance field for the given shape.
    /// </summary>
    /// <param name="output">The pixmap where the resulting signed distance field is generated.</param>
    /// <param name="shape">The shape to generate the field for.</param>
    /// <param name="range">
    /// The width of the range around the shape between the minimum and maximum representable signed distance.
    /// </param>
    /// <param name="scale">The scale used to convert shape units to distance field pixels.</param>
    /// <param name="translate">The translation of the shape in shape units.</param>
    public static void GenerateMSDF
    (
        Pixmap<Color3b> output,
        Shape shape,
        double range,
        Vector2 scale,
        Vector2 translate
    ) => GenerateMSDF
    (
        output,
        c => new Color3b(c),
        shape,
        new Rectangle(0, 0, output.Width, output.Height),
        range,
        scale,
        translate
    );

    /// <summary>
    /// Generates a multi-channel signed distance field for the given shape.
    /// </summary>
    /// <param name="output">The pixmap where the resulting signed distance field is generated.</param>
    /// <param name="shape">The shape to generate the field for.</param>
    /// <param name="region">The region within the shape to generate the field for.</param>
    /// <param name="range">
    /// The width of the range around the shape between the minimum and maximum representable signed distance.
    /// </param>
    /// <param name="scale">The scale used to convert shape units to distance field pixels.</param>
    /// <param name="translate">The translation of the shape in shape units.</param>
    public static void GenerateMSDF
    (
        Pixmap<Color3> output,
        Shape shape,
        Rectangle region,
        double range,
        Vector2 scale,
        Vector2 translate
    ) => GenerateMSDF(output, c => c, shape, region, range, scale, translate);

    /// <summary>
    /// Generates a multi-channel signed distance field for the given shape.
    /// </summary>
    /// <param name="output">The pixmap where the resulting signed distance field is generated.</param>
    /// <param name="shape">The shape to generate the field for.</param>
    /// <param name="region">The region within the shape to generate the field for.</param>
    /// <param name="range">
    /// The width of the range around the shape between the minimum and maximum representable signed distance.
    /// </param>
    /// <param name="scale">The scale used to convert shape units to distance field pixels.</param>
    /// <param name="translate">The translation of the shape in shape units.</param>
    public static void GenerateMSDF
    (
        Pixmap<Color3b> output,
        Shape shape,
        Rectangle region,
        double range,
        Vector2 scale,
        Vector2 translate
    ) => GenerateMSDF(output, c => new Color3b(c), shape, region, range, scale, translate);

    /// <summary>
    /// Generates a multi-channel signed distance field for the given shape.
    /// </summary>
    /// <param name="output">The pixmap where the resulting signed distance field is generated.</param>
    /// <param name="shape">The shape to generate the field for.</param>
    /// <param name="region">The region within the shape to generate the field for.</param>
    /// <param name="range">
    /// The width of the range around the shape between the minimum and maximum representable signed distance.
    /// </param>
    /// <param name="scale">The scale used to convert shape units to distance field pixels.</param>
    /// <param name="translate">The translation of the shape in shape units.</param>
    public static void GenerateMSDF
    (
        Pixmap<Color> output,
        Shape shape,
        Rectangle region,
        double range,
        Vector2 scale,
        Vector2 translate
    ) => GenerateMSDF(output, c => c.ToColor(), shape, region, range, scale, translate);

    /// <summary>
    /// Generates a field using the shared contour selector when contours do not overlap.
    /// Set <paramref name="useCache"/> to false to evaluate every edge at every pixel.
    /// </summary>
    public static void GenerateMSDF(Pixmap<Color3> output, Shape shape, Rectangle region, double range,
        Vector2 scale, Vector2 translate, bool nonOverlapping, bool useCache = true) =>
        GenerateMSDF(output, c => c, shape, region, range, scale, translate, nonOverlapping, useCache);

    /// <inheritdoc cref="GenerateMSDF(Pixmap{Color3}, Shape, Rectangle, double, Vector2, Vector2, bool, bool)"/>
    public static void GenerateMSDF(Pixmap<Color3b> output, Shape shape, Rectangle region, double range,
        Vector2 scale, Vector2 translate, bool nonOverlapping, bool useCache = true) =>
        GenerateMSDF(output, c => new Color3b(c), shape, region, range, scale, translate, nonOverlapping, useCache);

    /// <inheritdoc cref="GenerateMSDF(Pixmap{Color3}, Shape, Rectangle, double, Vector2, Vector2, bool, bool)"/>
    public static void GenerateMSDF(Pixmap<Color> output, Shape shape, Rectangle region, double range,
        Vector2 scale, Vector2 translate, bool nonOverlapping, bool useCache = true) =>
        GenerateMSDF(output, c => c.ToColor(), shape, region, range, scale, translate, nonOverlapping, useCache);

    private static void GenerateMSDF<TPixel>
    (
        Pixmap<TPixel> output,
        Func<Color3, TPixel> converter,
        Shape shape,
        Rectangle region,
        double range,
        Vector2 scale,
        Vector2 translate,
        bool nonOverlapping = false,
        bool useCache = true
    ) where TPixel : struct
    {
        var contours = new EdgeData[shape.Contours.Count][];
        var windings = new int[contours.Length];
        for (var i = 0; i < contours.Length; i++)
        {
            var edges = shape.Contours[i].Edges;
            contours[i] = new EdgeData[edges.Count];
            for (var j = 0; j < edges.Count; j++)
            {
                contours[i][j] = new EdgeData(edges[(j + edges.Count - 1) % edges.Count],
                    edges[j], edges[(j + 1) % edges.Count]);
            }
            windings[i] = shape.Contours[i].Winding;
        }

        var horizontalStart = Math.Min(Math.Max(0, region.Left), output.Width);
        var verticalStart = Math.Min(Math.Max(0, region.Top), output.Height);
        var horizontalEnd = Math.Min(Math.Max(0, region.Right), output.Width);
        var verticalEnd = Math.Min(Math.Max(0, region.Bottom), output.Height);
        Parallel.For(verticalStart, verticalEnd,
            () => new Scratch(contours, nonOverlapping),
            (y, _, scratch) =>
            {
                var row = shape.InverseYAxis ? verticalEnd - (y - verticalStart) - 1 : y;
                var reverse = scratch.Reverse;
                scratch.Reverse = !reverse;
                for (var n = 0; n < horizontalEnd - horizontalStart; n++)
                {
                    var x = reverse ? horizontalEnd - 1 - n : horizontalStart + n;
                    var p = (new Vector2(x, y) - region.Location.ToVector() - translate) / scale;
                    p += new Vector2(0.5f, 0.5f);
                    var distance = EvaluateMSDF(contours, windings, scratch, p, nonOverlapping, useCache);
                    output[x, row] = converter(new Color3((float)(distance.R / range) + 0.5f,
                        (float)(distance.G / range) + 0.5f, (float)(distance.B / range) + 0.5f));
                }
                return scratch;
            }, _ => { });
    }

    // Port of msdfgen's MultiDistanceSelector and OverlappingContourCombiner.
    // Cache entries are per worker and per edge, never shared across pixels or workers.
    private struct EdgeCache
    {
        public Vector2 Point;
        public double AbsDistance, ADomain, BDomain, APerpendicular, BPerpendicular;
        public bool Valid;
    }

    // Built-in segments are immutable during generation. Cache the endpoint and corner geometry
    // once rather than evaluating four directions and four normalizations for each relevant pixel.
    // Custom segments retain the original virtual calls because their behavior is not known here.
    private readonly struct EdgeData
    {
        public readonly EdgeSegment Prev, Edge, Next;
        public readonly bool BuiltIn, StaticCorner;
        public readonly Vector2 Start, End, StartDirection, EndDirection, StartBisector, EndBisector;

        private static bool IsBuiltIn(EdgeSegment edge)
        {
            var type = edge.GetType();
            return type == typeof(LinearSegment) || type == typeof(QuadraticSegment) || type == typeof(CubicSegment);
        }

        public EdgeData(EdgeSegment prev, EdgeSegment edge, EdgeSegment next)
        {
            Prev = prev; Edge = edge; Next = next;
            BuiltIn = IsBuiltIn(edge);
            StaticCorner = BuiltIn && IsBuiltIn(prev) && IsBuiltIn(next);
            Start = End = StartDirection = EndDirection = StartBisector = EndBisector = default;
            if (!StaticCorner)
            {
                return;
            }
            Start = edge.GetPoint(0);
            End = edge.GetPoint(1);
            StartDirection = Normalize(edge.GetDirection(0));
            EndDirection = Normalize(edge.GetDirection(1));
            StartBisector = Normalize(Normalize(prev.GetDirection(1)) + StartDirection);
            EndBisector = Normalize(EndDirection + Normalize(next.GetDirection(0)));
        }
    }

    private struct ChannelSelector
    {
        public SignedDistance TrueDistance;
        public double Negative, Positive;
        public EdgeSegment NearEdge;
        public double NearParam;

        public void Reset(double delta)
        {
            TrueDistance.Distance += (TrueDistance.Distance < 0 ? -delta : delta);
            Negative = -Math.Abs(TrueDistance.Distance);
            Positive = Math.Abs(TrueDistance.Distance);
            NearEdge = null;
            NearParam = 0;
        }

        public bool Relevant(in EdgeCache cache, double delta)
        {
            return cache.AbsDistance - delta <= Math.Abs(TrueDistance.Distance) ||
                Math.Abs(cache.ADomain) < delta || Math.Abs(cache.BDomain) < delta ||
                (cache.ADomain > 0 && (cache.APerpendicular < 0
                    ? cache.APerpendicular + delta >= Negative : cache.APerpendicular - delta <= Positive)) ||
                (cache.BDomain > 0 && (cache.BPerpendicular < 0
                    ? cache.BPerpendicular + delta >= Negative : cache.BPerpendicular - delta <= Positive));
        }

        public void AddTrue(EdgeSegment edge, SignedDistance distance, double param)
        {
            if (distance < TrueDistance)
            {
                TrueDistance = distance;
                NearEdge = edge;
                NearParam = param;
            }
        }

        public void AddPerpendicular(double distance)
        {
            if (distance <= 0 && distance > Negative)
            {
                Negative = distance;
            }
            if (distance >= 0 && distance < Positive)
            {
                Positive = distance;
            }
        }

        public void Merge(in ChannelSelector other)
        {
            if (other.TrueDistance < TrueDistance)
            {
                TrueDistance = other.TrueDistance;
                NearEdge = other.NearEdge;
                NearParam = other.NearParam;
            }
            Negative = Math.Max(Negative, other.Negative);
            Positive = Math.Min(Positive, other.Positive);
        }

        public double Distance(Vector2 p)
        {
            var result = TrueDistance.Distance < 0 ? Negative : Positive;
            if (NearEdge != null)
            {
                var d = TrueDistance;
                NearEdge.DistanceToPseudoDistance(ref d, p, NearParam);
                if (Math.Abs(d.Distance) < Math.Abs(result))
                {
                    result = d.Distance;
                }
            }
            return result;
        }
    }

    private struct Selector
    {
        public ChannelSelector R, G, B;
        public Vector2 Point;

        public static Selector Create()
        {
            var result = new Selector();
            result.R.TrueDistance = result.G.TrueDistance = result.B.TrueDistance = SignedDistance.Infinite;
            return result;
        }

        public void Reset(Vector2 p)
        {
            var delta = 1.001 * (p - Point).Length();
            R.Reset(delta);
            G.Reset(delta);
            B.Reset(delta);
            Point = p;
        }

        public void Add(ref EdgeCache cache, in EdgeData data, bool useCache)
        {
            var edge = data.Edge;
            var color = edge.Color;
            if (color == EdgeColor.Black)
            {
                return;
            }
            if (useCache && data.BuiltIn && cache.Valid)
            {
                var delta = 1.001 * (Point - cache.Point).Length();
                if (((color & EdgeColor.Red) == 0 || !R.Relevant(cache, delta)) &&
                    ((color & EdgeColor.Green) == 0 || !G.Relevant(cache, delta)) &&
                    ((color & EdgeColor.Blue) == 0 || !B.Relevant(cache, delta)))
                {
                    return;
                }
            }

            var distance = edge.GetSignedDistance(Point, out var param);
            if ((color & EdgeColor.Red) != 0)
            {
                R.AddTrue(edge, distance, param);
            }
            if ((color & EdgeColor.Green) != 0)
            {
                G.AddTrue(edge, distance, param);
            }
            if ((color & EdgeColor.Blue) != 0)
            {
                B.AddTrue(edge, distance, param);
            }
            cache.Point = Point;
            cache.AbsDistance = Math.Abs(distance.Distance);
            cache.Valid = true;

            var ap = Point - (data.StaticCorner ? data.Start : edge.GetPoint(0));
            var bp = Point - (data.StaticCorner ? data.End : edge.GetPoint(1));
            var aDir = data.StaticCorner ? data.StartDirection : Normalize(edge.GetDirection(0));
            var bDir = data.StaticCorner ? data.EndDirection : Normalize(edge.GetDirection(1));
            var aBisector = data.StaticCorner ? data.StartBisector : Normalize(Normalize(data.Prev.GetDirection(1)) + aDir);
            var bBisector = data.StaticCorner ? data.EndBisector : Normalize(bDir + Normalize(data.Next.GetDirection(0)));
            var ad = Vector2.Dot(ap, aBisector);
            var bd = -Vector2.Dot(bp, bBisector);
            if (ad > 0)
            {
                var pd = distance.Distance;
                if (Perpendicular(ref pd, ap, -aDir))
                {
                    pd = -pd;
                    AddPerpendicular(color, pd);
                }
                cache.APerpendicular = pd;
            }
            if (bd > 0)
            {
                var pd = distance.Distance;
                if (Perpendicular(ref pd, bp, bDir))
                {
                    AddPerpendicular(color, pd);
                }
                cache.BPerpendicular = pd;
            }
            cache.ADomain = ad;
            cache.BDomain = bd;
        }

        private void AddPerpendicular(EdgeColor color, double distance)
        {
            if ((color & EdgeColor.Red) != 0)
            {
                R.AddPerpendicular(distance);
            }
            if ((color & EdgeColor.Green) != 0)
            {
                G.AddPerpendicular(distance);
            }
            if ((color & EdgeColor.Blue) != 0)
            {
                B.AddPerpendicular(distance);
            }
        }

        public void Merge(in Selector other)
        {
            R.Merge(other.R);
            G.Merge(other.G);
            B.Merge(other.B);
        }

        public MultiDistance Distance()
        {
            var r = R.Distance(Point);
            var g = G.Distance(Point);
            var b = B.Distance(Point);
            return new MultiDistance { R = r, G = g, B = b, Median = ExtraMath.Median(r, g, b) };
        }
    }

    private static Vector2 Normalize(Vector2 v) => v.LengthSquared() > 0 ? Vector2.Normalize(v) : Vector2.Zero;

    private static bool Perpendicular(ref double distance, Vector2 ep, Vector2 direction)
    {
        if (Vector2.Dot(ep, direction) <= 0)
        {
            return false;
        }
        var perpendicular = ep.Cross(direction);
        if (Math.Abs(perpendicular) >= Math.Abs(distance))
        {
            return false;
        }
        distance = perpendicular;
        return true;
    }

    private sealed class Scratch
    {
        public readonly Selector[] Selectors;
        public readonly EdgeCache[][] Caches;
        public readonly MultiDistance[] Distances;
        public bool Reverse;
        public readonly bool[] HasCustomEdge;

        public Scratch(EdgeData[][] contours, bool nonOverlapping)
        {
            Selectors = new Selector[nonOverlapping ? 1 : contours.Length];
            HasCustomEdge = new bool[Selectors.Length];
            for (var i = 0; i < contours.Length; i++)
            {
                foreach (var edge in contours[i])
                {
                    if (!edge.BuiltIn)
                    {
                        HasCustomEdge[nonOverlapping ? 0 : i] = true;
                    }
                }
            }
            for (var i = 0; i < Selectors.Length; i++)
            {
                Selectors[i] = Selector.Create();
            }
            Caches = new EdgeCache[contours.Length][];
            for (var i = 0; i < contours.Length; i++)
            {
                Caches[i] = new EdgeCache[contours[i].Length];
            }
            Distances = new MultiDistance[contours.Length];
        }
    }

    private static MultiDistance EvaluateMSDF(EdgeData[][] contours, int[] windings, Scratch scratch,
        Vector2 p, bool nonOverlapping, bool useCache)
    {
        var selectors = scratch.Selectors;
        for (var i = 0; i < selectors.Length; i++)
        {
            if (scratch.HasCustomEdge[i])
            {
                selectors[i] = Selector.Create();
            }
            selectors[i].Reset(p);
        }
        for (var i = 0; i < contours.Length; i++)
        {
            var edges = contours[i];
            ref var selector = ref selectors[nonOverlapping ? 0 : i];
            for (var j = 0; j < edges.Length; j++)
            {
                selector.Add(ref scratch.Caches[i][j], edges[j], useCache);
            }
        }
        if (nonOverlapping)
        {
            return selectors[0].Distance();
        }

        var shape = Selector.Create();
        var inner = Selector.Create();
        var outer = Selector.Create();
        shape.Reset(p);
        inner.Reset(p);
        outer.Reset(p);
        for (var i = 0; i < contours.Length; i++)
        {
            var distance = selectors[i].Distance();
            scratch.Distances[i] = distance;
            shape.Merge(selectors[i]);
            if (windings[i] > 0 && distance.Median >= 0)
            {
                inner.Merge(selectors[i]);
            }
            if (windings[i] < 0 && distance.Median <= 0)
            {
                outer.Merge(selectors[i]);
            }
        }
        var shapeDistance = shape.Distance();
        var innerDistance = inner.Distance();
        var outerDistance = outer.Distance();
        var innerScalar = innerDistance.Median;
        var outerScalar = outerDistance.Median;
        MultiDistance result;
        int winding;
        if (innerScalar >= 0 && Math.Abs(innerScalar) <= Math.Abs(outerScalar))
        {
            result = innerDistance;
            winding = 1;
            for (var i = 0; i < contours.Length; i++)
            {
                if (windings[i] > 0 && Math.Abs(scratch.Distances[i].Median) < Math.Abs(outerScalar) &&
                    scratch.Distances[i].Median > result.Median)
                {
                    result = scratch.Distances[i];
                }
            }
        }
        else if (outerScalar <= 0 && Math.Abs(outerScalar) < Math.Abs(innerScalar))
        {
            result = outerDistance;
            winding = -1;
            for (var i = 0; i < contours.Length; i++)
            {
                if (windings[i] < 0 && Math.Abs(scratch.Distances[i].Median) < Math.Abs(innerScalar) &&
                    scratch.Distances[i].Median < result.Median)
                {
                    result = scratch.Distances[i];
                }
            }
        }
        else
        {
            return shapeDistance;
        }

        for (var i = 0; i < contours.Length; i++)
        {
            if (windings[i] != winding && scratch.Distances[i].Median * result.Median >= 0 &&
                Math.Abs(scratch.Distances[i].Median) < Math.Abs(result.Median))
            {
                result = scratch.Distances[i];
            }
        }
        return result.Median == shapeDistance.Median ? shapeDistance : result;
    }

    private static readonly EdgeColor[] _switchColors = { EdgeColor.Cyan, EdgeColor.Magenta, EdgeColor.Yellow };

    /// <summary>
    /// Assigns colours to edges of the given shape in accordance to the multi-channel distance field algorithm. May
    /// split some edges if necessary.
    /// </summary>
    /// <param name="shape">The shape.</param>
    /// <param name="angleThreshold">
    /// The maximum angle (in radians) to be considered a corner. Values below 1/2 Pi will be treated as the external
    /// angle.
    /// </param>
    /// <param name="seed">The seed value used as the initial starting point for colour switching.</param>
    public static void EdgeColoringSimple(Shape shape, double angleThreshold, ulong seed = 0)
    {
        var crossThreshold = Math.Sin(angleThreshold);
        var corners = new List<int>();
        foreach (var contour in shape.Contours)
        {
            corners.Clear();

            if (contour.Edges.Count != 0)
            {
                var prevDirection = contour.Edges[^1].GetDirection(1);

                for (var j = 0; j < contour.Edges.Count; j++)
                {
                    var edge = contour.Edges[j];
                    if
                    (
                        IsCorner
                        (
                            Vector2.Normalize(prevDirection),
                            Vector2.Normalize(edge.GetDirection(0)),
                            crossThreshold
                        )
                    )
                    {
                        corners.Add(j);
                    }

                    prevDirection = edge.GetDirection(1);
                }
            }

            switch (corners.Count)
            {
                case 0:
                {
                    foreach (var edge in contour.Edges)
                    {
                        edge.Color = EdgeColor.White;
                    }

                    break;
                }
                case 1:
                {
                    EdgeColor[] colors = { EdgeColor.White, EdgeColor.White, EdgeColor.Black };
                    SwitchColor(ref colors[0], ref seed, EdgeColor.Black);
                    SwitchColor(ref colors[2], ref seed, EdgeColor.Black);

                    var corner = corners[0];

                    switch (contour.Edges.Count)
                    {
                        case >= 3:
                        {
                            var m = contour.Edges.Count;
                            for (var j = 0; j < m; j++)
                            {
                                // see edge-coloring.cpp in the original msdfgen
                                var magic = (int)(3 + (2.875f * j / (m - 1)) - 1.4375f + 0.5f) - 3;
                                contour.Edges[(corner + j) % m].Color = colors[1 + magic];
                            }

                            break;
                        }
                        case >= 1:
                        {
                            var parts = new EdgeSegment?[7];
                            contour.Edges[0].SplitInThirds
                            (
                                out parts[0 + (3 * corner)],
                                out parts[1 + (3 * corner)],
                                out parts[2 + (3 * corner)]
                            );

                            if (contour.Edges.Count >= 2)
                            {
                                contour.Edges[1].SplitInThirds
                                (
                                    out parts[3 - (3 * corner)],
                                    out parts[4 - (3 * corner)],
                                    out parts[5 - (3 * corner)]
                                );

                                parts[0]!.Color = colors[0];
                                parts[1]!.Color = colors[0];
                                parts[2]!.Color = colors[1];
                                parts[3]!.Color = colors[1];
                                parts[4]!.Color = colors[2];
                                parts[5]!.Color = colors[2];
                            }
                            else
                            {
                                parts[0]!.Color = colors[0];
                                parts[1]!.Color = colors[1];
                                parts[2]!.Color = colors[2];
                            }

                            contour.Edges.Clear();
                            for (var j = 0; parts[j] != null; j++)
                            {
                                contour.Edges.Add(parts[j]!);
                            }

                            break;
                        }
                    }

                    break;
                }
                default:
                {
                    var cornerCount = corners.Count;
                    var spline = 0;
                    var start = corners[0];
                    var m = contour.Edges.Count;
                    var color = EdgeColor.White;
                    SwitchColor(ref color, ref seed, EdgeColor.Black);
                    var initialColor = color;
                    for (var j = 0; j < m; j++)
                    {
                        var index = (start + j) % m;
                        if (spline + 1 < cornerCount && corners[spline + 1] == index)
                        {
                            spline++;
                            SwitchColor
                            (
                                ref color,
                                ref seed,
                                (EdgeColor)((spline == cornerCount - 1 ? 1 : 0) * (int)initialColor)
                            );
                        }

                        contour.Edges[index].Color = color;
                    }

                    break;
                }
            }
        }
    }

    private static void SwitchColor(ref EdgeColor color, ref ulong seed, EdgeColor banned)
    {
        var combined = color & banned;

        if (combined is EdgeColor.Red or EdgeColor.Green or EdgeColor.Blue)
        {
            color = combined ^ EdgeColor.White;
            return;
        }

        if (color is EdgeColor.Black or EdgeColor.White)
        {
            color = _switchColors[seed % 3];
            seed /= 3;
            return;
        }

        var shifted = (int)color << (int)(1 + (seed & 1));
        color = (EdgeColor)((shifted | (shifted >> 3)) & (int)EdgeColor.White);
        seed >>= 1;
    }

    private static bool IsCorner(Vector2 firstDirection, Vector2 secondDirection, double crossThreshold)
    {
        return Vector2.Dot
        (
            firstDirection,
            secondDirection
        ) <= 0 || Math.Abs(firstDirection.Cross(secondDirection)) > crossThreshold;
    }

    private static bool PixelClash(Color4 first, Color4 second, double threshold)
    {
        var firstIn = (first.R > .5f ? 1 : 0) + (first.G > .5f ? 1 : 0) + (first.B > .5f ? 1 : 0) >= 2;
        var secondIn = (second.R > .5f ? 1 : 0) + (second.G > .5f ? 1 : 0) + (second.B > .5f ? 1 : 0) >= 2;
        if (firstIn != secondIn)
        {
            return false;
        }

        if
        (
            (first.R > .5f && first is { G: > .5f, B: > .5f }) ||
            (first.R < .5f && first is { G: < .5f, B: < .5f }) ||
            (second.R > .5f && second is { G: > .5f, B: > .5f }) ||
            (second.R < .5f && second is { G: < .5f, B: < .5f })
        )
        {
            return false;
        }

        float aa, ab, ba, bb, ac, bc;

        if (first.R > .5f != second.R > .5f && first.R < .5f != second.R < .5f)
        {
            aa = first.R;
            ba = second.R;
            if (first.G > .5f != second.G > .5f && first.G < .5f != second.G < .5f)
            {
                ab = first.G;
                bb = second.G;
                ac = first.B;
                bc = second.B;
            }
            else if (first.B > .5f != second.B > .5f && first.B < .5f != second.B < .5f)
            {
                ab = first.B;
                bb = second.B;
                ac = first.G;
                bc = second.G;
            }
            else
            {
                return false;
            }
        }
        else if
        (
            first.G > .5f != second.G > .5f &&
            first.G < .5f != second.G < .5f &&
            first.B > .5f != second.B > .5f &&
            first.B < .5f != second.B < .5f
        )
        {
            aa = first.G;
            ba = second.G;
            ab = first.B;
            bb = second.B;
            ac = first.R;
            bc = second.R;
        }
        else
        {
            return false;
        }

        return Math.Abs(aa - ba) >= threshold &&
               Math.Abs(ab - bb) >= threshold &&
               Math.Abs(ac - .5f) >= Math.Abs(bc - .5f);
    }

    private static bool PixelClash(Color a, Color b, double threshold)
    {
        var af = new Color4(a);
        var bf = new Color4(b);

        return PixelClash(af, bf, threshold);
    }

    private struct Clash
    {
        public int X;
        public int Y;
    }

    /// <summary>
    /// Predicts potential artifacts caused by the interpolation of the MSDF and corrects them by converting nearby
    /// texels to single-channel.
    /// </summary>
    /// <param name="output">The multi-channel signed distance field.</param>
    /// <param name="region">The region within which to apply the correction.</param>
    /// <param name="threshold">The threshold distance between texels.</param>
    public static void CorrectErrors(Pixmap<Color4> output, Rectangle region, Vector2 threshold)
    {
        var clashes = new List<Clash>();
        var w = output.Width;
        var h = output.Height;

        var horizontalStart = Math.Min(Math.Max(0, region.Left), output.Width);
        var verticalStart = Math.Min(Math.Max(0, region.Top), output.Height);
        var horizontalEnd = Math.Min(Math.Max(0, region.Right), output.Width);
        var verticalEnd = Math.Min(Math.Max(0, region.Bottom), output.Height);

        for (var y = verticalStart; y < verticalEnd; y++)
        {
            for (var x = horizontalStart; x < horizontalEnd; x++)
            {
                if
                (
                    (x > 0 && PixelClash(output[x, y], output[x - 1, y], threshold.X)) ||
                    (x < w - 1 && PixelClash(output[x, y], output[x + 1, y], threshold.X)) ||
                    (y > 0 && PixelClash(output[x, y], output[x, y - 1], threshold.Y)) ||
                    (y < h - 1 && PixelClash(output[x, y], output[x, y + 1], threshold.Y))
                )
                {
                    clashes.Add(new Clash { X = x, Y = y });
                }
            }
        }

        for (var i = 0; i < clashes.Count; i++)
        {
            var pixel = output[clashes[i].X, clashes[i].Y];
            var med = ExtraMath.Median(pixel.R, pixel.G, pixel.B);
            pixel.R = med;
            pixel.G = med;
            pixel.B = med;
            output[clashes[i].X, clashes[i].Y] = pixel;
        }
    }

    /// <summary>
    /// Predicts potential artifacts caused by the interpolation of the MSDF and corrects them by converting nearby
    /// texels to single-channel.
    /// </summary>
    /// <param name="output">The multi-channel signed distance field.</param>
    /// <param name="region">The region within which to apply the correction.</param>
    /// <param name="threshold">The threshold distance between texels.</param>
    public static void CorrectErrors(Pixmap<Color> output, Rectangle region, Vector2 threshold)
    {
        var clashes = new List<Clash>();
        var w = output.Width;
        var h = output.Height;

        var horizontalStart = Math.Min(Math.Max(0, region.Left), output.Width);
        var verticalStart = Math.Min(Math.Max(0, region.Top), output.Height);
        var horizontalEnd = Math.Min(Math.Max(0, region.Right), output.Width);
        var verticalEnd = Math.Min(Math.Max(0, region.Bottom), output.Height);

        for (var y = verticalStart; y < verticalEnd; y++)
        {
            for (var x = horizontalStart; x < horizontalEnd; x++)
            {
                if
                (
                    (x > 0 && PixelClash(output[x, y], output[x - 1, y], threshold.X)) ||
                    (x < w - 1 && PixelClash(output[x, y], output[x + 1, y], threshold.X)) ||
                    (y > 0 && PixelClash(output[x, y], output[x, y - 1], threshold.Y)) ||
                    (y < h - 1 && PixelClash(output[x, y], output[x, y + 1], threshold.Y))
                )
                {
                    clashes.Add(new Clash { X = x, Y = y });
                }
            }
        }

        for (var i = 0; i < clashes.Count; i++)
        {
            var pixel = output[clashes[i].X, clashes[i].Y];
            var median = ExtraMath.Median(pixel.R, pixel.G, pixel.B);

            pixel = Color.FromArgb(median, median, median, pixel.A);
            output[clashes[i].X, clashes[i].Y] = pixel;
        }
    }
}
