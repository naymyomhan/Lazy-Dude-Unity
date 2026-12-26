using System.Collections.Generic;
using UnityEngine;

namespace LazyDude
{
    /// <summary>
    /// The lines of a wire capsule, for whatever draws lines: <see cref="Debug.DrawLine(Vector3, Vector3)"/> shows them in
    /// the game, Handles and Gizmos in the editor.
    /// </summary>
    public static class CapsuleLines
    {
        const int Around = 12, Up = 4;   // sides of a ring, steps from the ring to the pole
        static readonly List<Vector3> lines = new List<Vector3>();

        /// <summary>
        /// Both ends of every line, one line after the other: points 0 and 1, 2 and 3. The list is used again by the next
        /// call. A capsule without length is a sphere.
        /// </summary>
        /// <param name="start">Centre of the sphere at one end.</param>
        /// <param name="end">Centre of the sphere at the other end.</param>
        /// <param name="radius">Metres.</param>
        public static IReadOnlyList<Vector3> Of(Vector3 start, Vector3 end, float radius)
        {
            lines.Clear();
            Vector3 way = end - start;
            var turn = way.sqrMagnitude > 1e-8f ? Quaternion.FromToRotation(Vector3.up, way) : Quaternion.identity;
            Vector3 On(Vector3 centre, int side, float height)
            {
                float around = side * 2f * Mathf.PI / Around, high = height * 0.5f * Mathf.PI / Up;
                return centre + turn * new Vector3(Mathf.Cos(around) * Mathf.Cos(high), Mathf.Sin(high), Mathf.Sin(around) * Mathf.Cos(high)) * radius;
            }
            void Line(Vector3 a, Vector3 b) { lines.Add(a); lines.Add(b); }

            for (int side = 0; side < Around; side++)
            {
                Line(On(start, side, 0f), On(end, side, 0f));
                for (int step = 0; step < Up; step++)
                {
                    Line(On(end, side, step), On(end, side + 1, step));
                    Line(On(end, side, step), On(end, side, step + 1));
                    Line(On(start, side, -step), On(start, side + 1, -step));
                    Line(On(start, side, -step), On(start, side, -step - 1));
                }
            }
            return lines;
        }
    }
}
