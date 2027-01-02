using System;
using System.Collections.Generic;
using UnityEngine;

namespace Deadpress.ArtAudio
{
    /// <summary>
    /// Procedural WebGL-safe 3D mesh generator for sculpted 1920s printer hands,
    /// articulated phalanges, prosthetics, bandaged stumps, and tabletop Sundry props.
    /// Every mesh guarantees outward triangle winding (mirrored hands flip winding),
    /// clean UVs aligned with WoodcutPrintArt textures, valid normals, and zero degenerate triangles.
    /// </summary>
    public static class PrinterHandMeshBuilder
    {
        public sealed class HandMeshSet : IDisposable
        {
            private bool _disposed;

            public bool IsLeft { get; private set; }
            public Mesh ForearmSleeveMesh { get; private set; }
            public Mesh ShirtCuffMesh { get; private set; }
            public Mesh PalmMesh { get; private set; }
            public Mesh ProximalPhalanxMesh { get; private set; }
            public Mesh MiddlePhalanxMesh { get; private set; }
            public Mesh DistalPhalanxMesh { get; private set; }
            public Mesh ThumbBaseMesh { get; private set; }
            public Mesh ThumbTipMesh { get; private set; }
            public Mesh GauzeStumpMesh { get; private set; }
            public Mesh BrassThimbleMesh { get; private set; }
            public Mesh IronKnuckleSplintMesh { get; private set; }
            public Mesh BloodNibMesh { get; private set; }

            internal HandMeshSet(
                bool isLeft,
                Mesh forearmSleeveMesh,
                Mesh shirtCuffMesh,
                Mesh palmMesh,
                Mesh proximalPhalanxMesh,
                Mesh middlePhalanxMesh,
                Mesh distalPhalanxMesh,
                Mesh thumbBaseMesh,
                Mesh thumbTipMesh,
                Mesh gauzeStumpMesh,
                Mesh brassThimbleMesh,
                Mesh ironKnuckleSplintMesh,
                Mesh bloodNibMesh)
            {
                IsLeft = isLeft;
                ForearmSleeveMesh = forearmSleeveMesh;
                ShirtCuffMesh = shirtCuffMesh;
                PalmMesh = palmMesh;
                ProximalPhalanxMesh = proximalPhalanxMesh;
                MiddlePhalanxMesh = middlePhalanxMesh;
                DistalPhalanxMesh = distalPhalanxMesh;
                ThumbBaseMesh = thumbBaseMesh;
                ThumbTipMesh = thumbTipMesh;
                GauzeStumpMesh = gauzeStumpMesh;
                BrassThimbleMesh = brassThimbleMesh;
                IronKnuckleSplintMesh = ironKnuckleSplintMesh;
                BloodNibMesh = bloodNibMesh;
            }

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;

                SafeDestroy(ForearmSleeveMesh);
                SafeDestroy(ShirtCuffMesh);
                SafeDestroy(PalmMesh);
                SafeDestroy(ProximalPhalanxMesh);
                SafeDestroy(MiddlePhalanxMesh);
                SafeDestroy(DistalPhalanxMesh);
                SafeDestroy(ThumbBaseMesh);
                SafeDestroy(ThumbTipMesh);
                SafeDestroy(GauzeStumpMesh);
                SafeDestroy(BrassThimbleMesh);
                SafeDestroy(IronKnuckleSplintMesh);
                SafeDestroy(BloodNibMesh);

                ForearmSleeveMesh = null;
                ShirtCuffMesh = null;
                PalmMesh = null;
                ProximalPhalanxMesh = null;
                MiddlePhalanxMesh = null;
                DistalPhalanxMesh = null;
                ThumbBaseMesh = null;
                ThumbTipMesh = null;
                GauzeStumpMesh = null;
                BrassThimbleMesh = null;
                IronKnuckleSplintMesh = null;
                BloodNibMesh = null;
            }

            private static void SafeDestroy(Mesh mesh)
            {
                if (mesh == null) return;
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(mesh);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(mesh);
                }
            }
        }

        private const float DegenerateAreaEpsSq = 1e-12f;

        /// <summary>
        /// Builds a complete sculpted 3D printer hand mesh set mirrored cleanly for left vs right hand.
        /// Triangle winding is automatically flipped when mirroring X so backface culling never hides faces.
        /// Wrist anchor sits at (0, 0, 0); palm extends toward +Y with dorsal surface facing -Z.
        /// Each phalanx/prosthetic has its articulation pivot at (0, 0, 0) extending along +Y.
        /// </summary>
        public static HandMeshSet BuildHandMeshSet(bool isLeft)
        {
            string tag = isLeft ? "Left" : "Right";
            return new HandMeshSet(
                isLeft,
                BuildForearmSleeveMesh(tag, isLeft),
                BuildShirtCuffMesh(tag, isLeft),
                BuildPalmMesh(tag, isLeft),
                BuildProximalPhalanxMesh(tag),
                BuildMiddlePhalanxMesh(tag),
                BuildDistalPhalanxMesh(tag),
                BuildThumbBaseMesh(tag, isLeft),
                BuildThumbTipMesh(tag, isLeft),
                BuildGauzeStumpMesh(tag, isLeft),
                BuildBrassThimbleMesh(tag),
                BuildIronKnuckleSplintMesh(tag),
                BuildBloodNibMesh(tag));
        }

        /// <summary>
        /// Builds a compact 3D tabletop prop mesh seated with its base at y = 0 for the CenterPress brass tray.
        /// Supported IDs: kerosene_flask, benzine_rag, lead_ration, bone_burnisher,
        /// smuggled_rag_paper, pneumatic_bribe, blood_tallow_taper, rosin_chalk.
        /// </summary>
        public static Mesh BuildSundryPropMesh(string sundryId)
        {
            string key = CompactKey(sundryId);
            if (key == "keroseneflask" || key == "kerosene" || key == "flask")
            {
                return BuildKeroseneFlaskMesh();
            }
            if (key == "benzinerag" || key == "benzine" || key == "rag")
            {
                return BuildBenzineRagMesh();
            }
            if (key == "boneburnisher" || key == "burnisher" || key == "bonefolder")
            {
                return BuildBoneBurnisherMesh();
            }
            if (key == "smuggledragpaper" || key == "ragpaper" || key == "paperroll" || key == "scroll")
            {
                return BuildSmuggledRagPaperMesh();
            }
            if (key == "pneumaticbribe" || key == "bribe" || key == "capsule")
            {
                return BuildPneumaticBribeMesh();
            }
            if (key == "bloodtallowtaper" || key == "tallowtaper" || key == "taper" || key == "candle")
            {
                return BuildBloodTallowTaperMesh();
            }
            if (key == "rosinchalk" || key == "rosin" || key == "chalk")
            {
                return BuildRosinChalkMesh();
            }
            return BuildLeadRationMesh();
        }

        // -----------------------------------------------------------------
        // Hand Anatomy Builders
        // -----------------------------------------------------------------

        private static Mesh BuildForearmSleeveMesh(string tag, bool isLeft)
        {
            MeshBuilder mb = new MeshBuilder(256, 384);
            const int radial = 16;
            const int rings = 7;

            // Extends back/down from wrist cuff (-0.048) toward bottom of camera frame (-0.285).
            float[] ys = { -0.285f, -0.238f, -0.188f, -0.138f, -0.095f, -0.064f, -0.048f };
            float[] rxs = { 0.082f, 0.077f, 0.070f, 0.063f, 0.059f, 0.063f, 0.056f };
            float[] rzs = { 0.054f, 0.050f, 0.045f, 0.040f, 0.037f, 0.040f, 0.036f };
            float[] vs = { 0.01f, 0.06f, 0.11f, 0.16f, 0.21f, 0.25f, 0.28f };
            float[] zOffsets = { 0.010f, 0.008f, 0.005f, 0.002f, 0.000f, 0.000f, 0.000f };

            int[,] grid = new int[rings, radial + 1];
            for (int r = 0; r < rings; r++)
            {
                for (int i = 0; i <= radial; i++)
                {
                    float u = i / (float)radial;
                    float ang = u * Mathf.PI * 2f;
                    // Subtle woolen sleeve folds.
                    float fold = 1f + 0.045f * Mathf.Sin(ang * 4f + r * 0.45f) + 0.025f * Mathf.Cos(ang * 6f - r * 0.35f);
                    float x = Mathf.Cos(ang) * rxs[r] * fold;
                    float z = Mathf.Sin(ang) * rzs[r] * fold + zOffsets[r];
                    grid[r, i] = mb.AddVertex(new Vector3(x, ys[r], z), new Vector2(u, vs[r]));
                }
            }

            for (int r = 0; r < rings - 1; r++)
            {
                for (int i = 0; i < radial; i++)
                {
                    mb.AddQuad(grid[r, i], grid[r + 1, i], grid[r + 1, i + 1], grid[r, i + 1]);
                }
            }

            mb.AddBottomCap(ys[0], rxs[0], rzs[0], zOffsets[0], radial, 0.5f, 0.02f);
            mb.AddTopCap(ys[rings - 1], rxs[rings - 1], rzs[rings - 1], zOffsets[rings - 1], radial, 0.5f, 0.27f);

            if (isLeft) mb.MirrorX();
            return mb.ToMesh("Hand_" + tag + "_ForearmSleeve");
        }

        private static Mesh BuildShirtCuffMesh(string tag, bool isLeft)
        {
            MeshBuilder mb = new MeshBuilder(256, 384);
            const int radial = 16;
            const int rings = 5;

            float[] ys = { -0.056f, -0.046f, -0.034f, -0.022f, -0.012f };
            float[] rxs = { 0.051f, 0.053f, 0.054f, 0.052f, 0.049f };
            float[] rzs = { 0.031f, 0.033f, 0.034f, 0.032f, 0.030f };
            float[] vs = { 0.285f, 0.315f, 0.350f, 0.382f, 0.408f };

            int[,] grid = new int[rings, radial + 1];
            for (int r = 0; r < rings; r++)
            {
                for (int i = 0; i <= radial; i++)
                {
                    float u = i / (float)radial;
                    float ang = u * Mathf.PI * 2f;
                    // Buttoned placket overlap ridge on lateral edge.
                    float seam = Mathf.Abs(Mathf.DeltaAngle(u * 360f, 180f)) < 26f ? 1.07f : 1.0f;
                    float x = Mathf.Cos(ang) * rxs[r] * seam;
                    float z = Mathf.Sin(ang) * rzs[r] * seam;
                    grid[r, i] = mb.AddVertex(new Vector3(x, ys[r], z), new Vector2(u, vs[r]));
                }
            }

            for (int r = 0; r < rings - 1; r++)
            {
                for (int i = 0; i < radial; i++)
                {
                    mb.AddQuad(grid[r, i], grid[r + 1, i], grid[r + 1, i + 1], grid[r, i + 1]);
                }
            }

            mb.AddBottomCap(ys[0], rxs[0], rzs[0], 0f, radial, 0.5f, 0.29f);
            mb.AddTopCap(ys[rings - 1], rxs[rings - 1], rzs[rings - 1], 0f, radial, 0.5f, 0.40f);

            // Sculpted brass cufflink stud protruding cleanly at lateral cuff seam.
            mb.AddFlatBox(
                new Vector3(-0.056f, -0.034f, -0.008f),
                new Vector3(0.012f, 0.014f, 0.014f),
                0.24f, 0.34f, 0.30f, 0.38f);
            mb.AddFlatBox(
                new Vector3(-0.062f, -0.034f, -0.008f),
                new Vector3(0.005f, 0.018f, 0.018f),
                0.25f, 0.33f, 0.30f, 0.37f);

            if (isLeft) mb.MirrorX();
            return mb.ToMesh("Hand_" + tag + "_ShirtCuff");
        }

        private static Mesh BuildPalmMesh(string tag, bool isLeft)
        {
            MeshBuilder mb = new MeshBuilder(420, 640);
            const int radial = 20;
            const int rings = 9;

            // Built canonically for right-hand layout (thumb on +X? Wait: for left hand dorsal view
            // facing camera (-Z toward viewer, +Y upward): thumb is on +X (right side of left hand)!
            // So build left-hand directly (+X = thumb) and mirror X + flip winding for right hand.)
            float[] tValues = { 0.00f, 0.14f, 0.28f, 0.44f, 0.60f, 0.74f, 0.86f, 0.94f, 1.00f };
            float[] ys = { -0.018f, -0.002f, 0.015f, 0.034f, 0.052f, 0.068f, 0.080f, 0.088f, 0.092f };
            float[] halfWidths = { 0.044f, 0.050f, 0.058f, 0.060f, 0.059f, 0.057f, 0.052f, 0.040f, 0.020f };
            float[] dorsalThick = { 0.017f, 0.020f, 0.022f, 0.023f, 0.022f, 0.020f, 0.018f, 0.013f, 0.007f };
            float[] palmarThick = { 0.016f, 0.020f, 0.024f, 0.022f, 0.019f, 0.017f, 0.015f, 0.011f, 0.006f };
            float[] xShifts = { 0.000f, 0.004f, 0.007f, 0.005f, 0.002f, 0.000f, -0.002f, -0.002f, -0.001f };

            int[,] grid = new int[rings, radial + 1];
            for (int r = 0; r < rings; r++)
            {
                float t = tValues[r];
                float vCoord = Mathf.Lerp(0.415f, 0.945f, t);

                for (int i = 0; i <= radial; i++)
                {
                    float uFrac = i / (float)radial;
                    float ang = uFrac * Mathf.PI * 2f;
                    float ca = Mathf.Cos(ang);
                    float sa = Mathf.Sin(ang);

                    // Squarer metacarpal cross-section for convincing bone silhouette.
                    float superX = Mathf.Sign(ca) * Mathf.Pow(Mathf.Abs(ca), 0.78f);
                    float superZ = Mathf.Sign(sa) * Mathf.Pow(Mathf.Abs(sa), 0.84f);

                    float x = superX * halfWidths[r] + xShifts[r];
                    float z = superZ * (sa < 0f ? dorsalThick[r] : palmarThick[r]);
                    float y = ys[r];

                    // Subtle dorsal transverse arch (-Z bows outward at center).
                    if (sa < 0f)
                    {
                        float arch = (1f - superX * superX) * 0.0065f * Mathf.Sin(t * Mathf.PI);
                        z -= arch;

                        // Raised extensor tendon ridges fanning from wrist to four knuckles.
                        if (t > 0.12f && t < 0.90f)
                        {
                            float tendonMask = Mathf.Sin(Mathf.InverseLerp(0.12f, 0.90f, t) * Mathf.PI);
                            float[] knuckleXs = { 0.036f, 0.012f, -0.013f, -0.036f };
                            float ridge = 0f;
                            for (int k = 0; k < 4; k++)
                            {
                                float tx = Mathf.Lerp(0.022f - k * 0.014f, knuckleXs[k], t);
                                float dist = Mathf.Abs(x - tx);
                                if (dist < 0.0085f)
                                {
                                    float local = 1f - dist / 0.0085f;
                                    ridge = Mathf.Max(ridge, local * local);
                                }
                            }
                            z -= ridge * 0.0046f * tendonMask;
                        }

                        // Sculpted knuckle domes along distal ridge.
                        if (t >= 0.70f && t <= 0.95f)
                        {
                            float ky = Mathf.Sin(Mathf.InverseLerp(0.70f, 0.95f, t) * Mathf.PI);
                            float[] knuckleXs = { 0.036f, 0.012f, -0.013f, -0.036f };
                            float dome = 0f;
                            for (int k = 0; k < 4; k++)
                            {
                                float dist = Mathf.Abs(x - knuckleXs[k]);
                                if (dist < 0.012f)
                                {
                                    float d = 1f - dist / 0.012f;
                                    dome = Mathf.Max(dome, d * d);
                                }
                            }
                            z -= dome * 0.0065f * ky;
                        }
                    }
                    else
                    {
                        // Gentle palmar hollow & thenar/hypothenar muscle pads.
                        float hollow = (1f - superX * superX) * 0.0050f * Mathf.Sin(t * Mathf.PI);
                        z -= hollow * (t > 0.30f && t < 0.80f ? 1f : 0f);
                    }

                    // Distinct angled thumb-thenar muscle saddle swelling on +X side.
                    if (ca > 0.15f && t >= 0.08f && t <= 0.56f)
                    {
                        float thenarT = Mathf.Sin(Mathf.InverseLerp(0.08f, 0.56f, t) * Mathf.PI);
                        float sideWeight = Mathf.Pow(ca, 1.35f);
                        x += 0.022f * thenarT * sideWeight;
                        z += (sa > 0f ? 0.009f : -0.003f) * thenarT * sideWeight;
                        y += 0.004f * thenarT * sideWeight;
                    }

                    // Natural knuckle arc across distal rim (middle highest, pinky lowest).
                    if (t > 0.65f)
                    {
                        float rim = Mathf.InverseLerp(0.65f, 1.0f, t);
                        float drop = (superX + 0.15f) * (superX + 0.15f) * 0.017f;
                        y -= drop * rim;
                    }

                    // Planar left-to-right UV mapping aligned to WoodcutPrintArt palm texture.
                    float uCoord = Mathf.Clamp01(0.5f + x / 0.165f);
                    grid[r, i] = mb.AddVertex(new Vector3(x, y, z), new Vector2(uCoord, vCoord));
                }
            }

            for (int r = 0; r < rings - 1; r++)
            {
                for (int i = 0; i < radial; i++)
                {
                    mb.AddQuad(grid[r, i], grid[r + 1, i], grid[r + 1, i + 1], grid[r, i + 1]);
                }
            }

            // Cap wrist & distal ridge.
            mb.AddBottomCap(ys[0], halfWidths[0], dorsalThick[0], 0f, radial, 0.5f, 0.415f);
            mb.AddTopCap(ys[rings - 1] - 0.004f, halfWidths[rings - 1], dorsalThick[rings - 1], 0f, radial, 0.5f, 0.945f);

            // Mirror X + flip winding for right hand (left hand keeps +X thumb directly).
            if (!isLeft) mb.MirrorX();
            return mb.ToMesh("Hand_" + tag + "_Palm");
        }

        private static Mesh BuildProximalPhalanxMesh(string tag)
        {
            return BuildRoundedPhalanx("Hand_" + tag + "_ProximalPhalanx", 0.046f, 0.0136f, 0.0118f, 0.0124f, 0.0108f, 0.06f, 0.44f, false);
        }

        private static Mesh BuildMiddlePhalanxMesh(string tag)
        {
            return BuildRoundedPhalanx("Hand_" + tag + "_MiddlePhalanx", 0.032f, 0.0118f, 0.0102f, 0.0108f, 0.0094f, 0.44f, 0.72f, false);
        }

        private static Mesh BuildDistalPhalanxMesh(string tag)
        {
            return BuildRoundedPhalanx("Hand_" + tag + "_DistalPhalanx", 0.028f, 0.0102f, 0.0076f, 0.0094f, 0.0072f, 0.72f, 0.96f, true);
        }

        private static Mesh BuildThumbBaseMesh(string tag, bool isLeft)
        {
            MeshBuilder mb = BuildRoundedPhalanxBuilder(0.038f, 0.0168f, 0.0145f, 0.0152f, 0.0132f, 0.08f, 0.52f, false, 0.003f);
            if (!isLeft) mb.MirrorX();
            return mb.ToMesh("Hand_" + tag + "_ThumbBase");
        }

        private static Mesh BuildThumbTipMesh(string tag, bool isLeft)
        {
            MeshBuilder mb = BuildRoundedPhalanxBuilder(0.032f, 0.0144f, 0.0106f, 0.0130f, 0.0096f, 0.52f, 0.96f, true, 0.002f);
            if (!isLeft) mb.MirrorX();
            return mb.ToMesh("Hand_" + tag + "_ThumbTip");
        }

        private static Mesh BuildRoundedPhalanx(
            string name,
            float length,
            float baseRx,
            float tipRx,
            float baseRz,
            float tipRz,
            float vStart,
            float vEnd,
            bool addNailRidge)
        {
            return BuildRoundedPhalanxBuilder(length, baseRx, tipRx, baseRz, tipRz, vStart, vEnd, addNailRidge, 0f).ToMesh(name);
        }

        private static MeshBuilder BuildRoundedPhalanxBuilder(
            float length,
            float baseRx,
            float tipRx,
            float baseRz,
            float tipRz,
            float vStart,
            float vEnd,
            bool addNailRidge,
            float slightBendX)
        {
            MeshBuilder mb = new MeshBuilder(220, 320);
            const int radial = 12;
            const int rings = 7;

            // Joint condyle bulge at y=0 so articulated MCP/PIP/DIP bends stay watertight.
            float[] ts = { -0.18f, 0.00f, 0.22f, 0.50f, 0.78f, 0.94f, 1.04f };
            float[] radMult = { 0.72f, 1.02f, 0.96f, 0.94f, 0.98f, 0.84f, 0.34f };

            int[,] grid = new int[rings, radial + 1];
            for (int r = 0; r < rings; r++)
            {
                float t = ts[r];
                float tClamped = Mathf.Clamp01(t);
                float rx = Mathf.Lerp(baseRx, tipRx, tClamped) * radMult[r];
                float rz = Mathf.Lerp(baseRz, tipRz, tClamped) * radMult[r];
                float y = t * length;
                float xOff = slightBendX * tClamped;
                float vCoord = Mathf.Lerp(vStart, vEnd, tClamped);

                for (int i = 0; i <= radial; i++)
                {
                    float u = i / (float)radial;
                    float ang = u * Mathf.PI * 2f;
                    float ca = Mathf.Cos(ang);
                    float sa = Mathf.Sin(ang);

                    float x = ca * rx + xOff;
                    float z = sa * rz;
                    // Subtle flat fingernail bed plateau on dorsal (-Z) distal tip.
                    if (addNailRidge && sa < -0.35f && t >= 0.45f && t <= 0.96f)
                    {
                        z *= 0.84f;
                        z -= 0.0012f;
                    }
                    // Natural finger pad cushion on palmar (+Z) tip.
                    if (addNailRidge && sa > 0.35f && t >= 0.30f && t <= 0.88f)
                    {
                        z += 0.0018f * Mathf.Sin(Mathf.InverseLerp(0.30f, 0.88f, t) * Mathf.PI);
                    }

                    grid[r, i] = mb.AddVertex(new Vector3(x, y, z), new Vector2(Mathf.Clamp01(0.5f + ca * 0.28f), vCoord));
                }
            }

            for (int r = 0; r < rings - 1; r++)
            {
                for (int i = 0; i < radial; i++)
                {
                    mb.AddQuad(grid[r, i], grid[r + 1, i], grid[r + 1, i + 1], grid[r, i + 1]);
                }
            }

            mb.AddBottomCap(ts[0] * length, baseRx * radMult[0], baseRz * radMult[0], 0f, radial, 0.5f, vStart);
            mb.AddTopCap(ts[rings - 1] * length, tipRx * radMult[rings - 1], tipRz * radMult[rings - 1], 0f, radial, 0.5f, vEnd);
            return mb;
        }

        private static Mesh BuildGauzeStumpMesh(string tag, bool isLeft)
        {
            MeshBuilder mb = new MeshBuilder(280, 420);
            const int radial = 14;
            const int rings = 9;

            // Bandaged stump cylinder with overlapping linen wrap ripples and rounded crimson crown.
            float[] ys = { -0.005f, 0.004f, 0.013f, 0.022f, 0.030f, 0.037f, 0.043f, 0.047f, 0.049f };
            float[] rxs = { 0.0145f, 0.0166f, 0.0156f, 0.0168f, 0.0154f, 0.0148f, 0.0124f, 0.0080f, 0.0030f };
            float[] rzs = { 0.0135f, 0.0154f, 0.0146f, 0.0156f, 0.0144f, 0.0138f, 0.0114f, 0.0074f, 0.0028f };
            float[] vs = { 0.08f, 0.16f, 0.24f, 0.32f, 0.40f, 0.46f, 0.51f, 0.54f, 0.56f };

            int[,] grid = new int[rings, radial + 1];
            for (int r = 0; r < rings; r++)
            {
                for (int i = 0; i <= radial; i++)
                {
                    float u = i / (float)radial;
                    float ang = u * Mathf.PI * 2f;
                    // Diagonal wrap spiral bias.
                    float wrapBump = r >= 1 && r <= 5 ? (1f + 0.06f * Mathf.Sin(ang * 2f + r * 1.4f)) : 1f;
                    float x = Mathf.Cos(ang) * rxs[r] * wrapBump;
                    float z = Mathf.Sin(ang) * rzs[r] * wrapBump;
                    grid[r, i] = mb.AddVertex(new Vector3(x, ys[r], z), new Vector2(Mathf.Lerp(0.28f, 0.72f, u), vs[r]));
                }
            }

            for (int r = 0; r < rings - 1; r++)
            {
                for (int i = 0; i < radial; i++)
                {
                    mb.AddQuad(grid[r, i], grid[r + 1, i], grid[r + 1, i + 1], grid[r, i + 1]);
                }
            }

            mb.AddBottomCap(ys[0], rxs[0], rzs[0], 0f, radial, 0.5f, 0.08f);
            mb.AddTopCap(ys[rings - 1], rxs[rings - 1], rzs[rings - 1], 0f, radial, 0.5f, 0.56f);

            // Folded knot ear protruding from side of bandage wrap.
            Vector3 k0 = new Vector3(0.013f, 0.018f, -0.005f);
            Vector3 k1 = new Vector3(0.025f, 0.024f, -0.003f);
            Vector3 k2 = new Vector3(0.024f, 0.013f, 0.003f);
            Vector3 k3 = new Vector3(0.013f, 0.028f, 0.004f);
            mb.AddFlatTetraOrWedge(k0, k1, k2, k3, 0.70f, 0.28f, 0.84f, 0.36f);

            if (!isLeft) mb.MirrorX();
            return mb.ToMesh("Hand_" + tag + "_GauzeStump");
        }

        private static Mesh BuildBrassThimbleMesh(string tag)
        {
            MeshBuilder mb = new MeshBuilder(360, 560);
            const int radial = 16;

            // Lathed ribbed dome profile with flared base collar.
            float[] ys = { -0.004f, 0.002f, 0.012f, 0.016f, 0.022f, 0.028f, 0.034f, 0.040f, 0.046f, 0.052f, 0.058f, 0.066f, 0.074f, 0.080f, 0.083f };
            float[] rs = { 0.0155f, 0.0185f, 0.0182f, 0.0148f, 0.0162f, 0.0144f, 0.0156f, 0.0138f, 0.0148f, 0.0130f, 0.0138f, 0.0122f, 0.0096f, 0.0056f, 0.0020f };
            float[] vs = { 0.06f, 0.10f, 0.18f, 0.24f, 0.30f, 0.37f, 0.44f, 0.51f, 0.58f, 0.65f, 0.71f, 0.78f, 0.85f, 0.90f, 0.93f };

            mb.AddLatheProfile(ys, rs, vs, radial, 0.24f, 0.76f);
            mb.AddBottomCap(ys[0], rs[0], rs[0], 0f, radial, 0.5f, 0.06f);
            mb.AddTopCap(ys[ys.Length - 1], rs[rs.Length - 1], rs[rs.Length - 1], 0f, radial, 0.5f, 0.93f);
            return mb.ToMesh("Hand_" + tag + "_BrassThimble");
        }

        private static Mesh BuildIronKnuckleSplintMesh(string tag)
        {
            MeshBuilder mb = new MeshBuilder(280, 420);

            // Armored multi-plate housing segments (flat-shaded crisp mechanical planes).
            mb.AddFlatBox(new Vector3(0f, 0.014f, 0f), new Vector3(0.029f, 0.030f, 0.024f), 0.30f, 0.10f, 0.70f, 0.38f);
            mb.AddFlatBox(new Vector3(0f, 0.044f, 0f), new Vector3(0.027f, 0.030f, 0.023f), 0.30f, 0.38f, 0.70f, 0.64f);
            mb.AddFlatBox(new Vector3(0f, 0.068f, 0f), new Vector3(0.025f, 0.022f, 0.021f), 0.30f, 0.64f, 0.70f, 0.80f);

            // Three protruding riveted brass cross-brace collars.
            float[] strapYs = { 0.008f, 0.034f, 0.060f };
            for (int i = 0; i < strapYs.Length; i++)
            {
                float w = 0.034f - i * 0.001f;
                float d = 0.028f - i * 0.001f;
                mb.AddFlatBox(new Vector3(0f, strapYs[i], 0f), new Vector3(w, 0.008f, d), 0.24f, 0.14f + i * 0.25f, 0.76f, 0.22f + i * 0.25f);
                // Side hinge rivets.
                mb.AddFlatBox(new Vector3(-w * 0.52f, strapYs[i], -0.004f), new Vector3(0.005f, 0.006f, 0.006f), 0.28f, 0.16f + i * 0.25f, 0.36f, 0.20f + i * 0.25f);
                mb.AddFlatBox(new Vector3(w * 0.52f, strapYs[i], -0.004f), new Vector3(0.005f, 0.006f, 0.006f), 0.64f, 0.16f + i * 0.25f, 0.72f, 0.20f + i * 0.25f);
            }

            // Two dorsal knuckle pivot domes.
            mb.AddFlatBox(new Vector3(0f, 0.029f, -0.013f), new Vector3(0.014f, 0.010f, 0.006f), 0.42f, 0.28f, 0.58f, 0.35f);
            mb.AddFlatBox(new Vector3(0f, 0.055f, -0.012f), new Vector3(0.013f, 0.009f, 0.006f), 0.42f, 0.52f, 0.58f, 0.59f);

            // Chisel-edged tapered iron tip wedge (y = 0.079 .. 0.095).
            mb.AddTaperedBox(
                new Vector3(0f, 0.079f, 0f),
                new Vector2(0.026f, 0.021f),
                new Vector2(0.004f, 0.004f),
                0.017f,
                0.30f, 0.80f, 0.70f, 0.96f);

            return mb.ToMesh("Hand_" + tag + "_IronKnuckleSplint");
        }

        private static Mesh BuildBloodNibMesh(string tag)
        {
            MeshBuilder mb = new MeshBuilder(320, 480);
            const int radial = 12;

            // Fluted brass ferrule socket mounting onto finger stump (y = -0.004 .. 0.036).
            float[] ys = { -0.004f, 0.002f, 0.032f, 0.036f, 0.042f, 0.046f };
            float[] rs = { 0.0140f, 0.0160f, 0.0148f, 0.0185f, 0.0185f, 0.0132f };
            float[] vs = { 0.06f, 0.12f, 0.34f, 0.38f, 0.42f, 0.45f };

            int[,] grid = new int[ys.Length, radial + 1];
            for (int r = 0; r < ys.Length; r++)
            {
                for (int i = 0; i <= radial; i++)
                {
                    float u = i / (float)radial;
                    float ang = u * Mathf.PI * 2f;
                    float flute = (r == 1 || r == 2) ? (1f + 0.09f * ((i & 1) == 0 ? 1f : -0.6f)) : 1f;
                    grid[r, i] = mb.AddVertex(
                        new Vector3(Mathf.Cos(ang) * rs[r] * flute, ys[r], Mathf.Sin(ang) * rs[r] * flute),
                        new Vector2(Mathf.Lerp(0.28f, 0.72f, u), vs[r]));
                }
            }
            for (int r = 0; r < ys.Length - 1; r++)
            {
                for (int i = 0; i < radial; i++)
                {
                    mb.AddQuad(grid[r, i], grid[r + 1, i], grid[r + 1, i + 1], grid[r, i + 1]);
                }
            }
            mb.AddBottomCap(ys[0], rs[0], rs[0], 0f, radial, 0.5f, 0.06f);
            mb.AddTopCap(ys[ys.Length - 1], rs[rs.Length - 1], rs[rs.Length - 1], 0f, radial, 0.5f, 0.45f);

            // Split-tine fountain-pen nib shoulders + two distinct sharp spikes separated by ink slit.
            mb.AddTaperedBoxOffset(
                new Vector3(-0.0085f, 0.044f, 0.0f),
                new Vector3(-0.0018f, 0.106f, -0.003f),
                new Vector2(0.012f, 0.007f),
                new Vector2(0.0018f, 0.0020f),
                0.28f, 0.45f, 0.48f, 0.96f);

            mb.AddTaperedBoxOffset(
                new Vector3(0.0085f, 0.044f, 0.0f),
                new Vector3(0.0018f, 0.106f, -0.003f),
                new Vector2(0.012f, 0.007f),
                new Vector2(0.0018f, 0.0020f),
                0.52f, 0.45f, 0.72f, 0.96f);

            // Collar bridge joining shoulders just below the breather slit.
            mb.AddFlatBox(new Vector3(0f, 0.052f, 0f), new Vector3(0.028f, 0.016f, 0.0085f), 0.30f, 0.45f, 0.70f, 0.58f);

            return mb.ToMesh("Hand_" + tag + "_BloodNib");
        }

        // -----------------------------------------------------------------
        // Tabletop Sundry Prop Builders (base seated cleanly at y = 0)
        // -----------------------------------------------------------------

        private static Mesh BuildKeroseneFlaskMesh()
        {
            MeshBuilder mb = new MeshBuilder(300, 480);
            const int radial = 14;
            float[] ys = { 0.000f, 0.006f, 0.028f, 0.054f, 0.072f, 0.082f, 0.098f, 0.104f, 0.114f };
            float[] rs = { 0.030f, 0.034f, 0.040f, 0.036f, 0.020f, 0.014f, 0.013f, 0.017f, 0.014f };
            float[] vs = { 0.04f, 0.10f, 0.28f, 0.52f, 0.68f, 0.76f, 0.86f, 0.92f, 0.98f };

            mb.AddLatheProfileElliptical(ys, rs, rs, 1.0f, 0.68f, vs, radial, 0f, 1f);
            mb.AddBottomCap(ys[0], rs[0], rs[0] * 0.68f, 0f, radial, 0.5f, 0.04f);
            mb.AddTopCap(ys[ys.Length - 1], rs[ys.Length - 1], rs[ys.Length - 1] * 0.68f, 0f, radial, 0.5f, 0.98f);

            // Side pouring loop handle.
            mb.AddFlatBox(new Vector3(0.036f, 0.072f, 0f), new Vector3(0.018f, 0.008f, 0.008f), 0.72f, 0.64f, 0.86f, 0.72f);
            mb.AddFlatBox(new Vector3(0.043f, 0.050f, 0f), new Vector3(0.008f, 0.042f, 0.008f), 0.80f, 0.34f, 0.88f, 0.68f);
            mb.AddFlatBox(new Vector3(0.036f, 0.032f, 0f), new Vector3(0.018f, 0.008f, 0.008f), 0.72f, 0.30f, 0.86f, 0.38f);
            return mb.ToMesh("Sundry_KeroseneFlask");
        }

        private static Mesh BuildBenzineRagMesh()
        {
            MeshBuilder mb = new MeshBuilder(240, 360);
            // Draped folded cloth bundle sitting flat on tray.
            mb.AddFlatBox(new Vector3(0f, 0.011f, 0f), new Vector3(0.092f, 0.022f, 0.068f), 0.08f, 0.14f, 0.92f, 0.62f);
            mb.AddTaperedBoxOffset(
                new Vector3(-0.006f, 0.020f, -0.004f),
                new Vector3(0.004f, 0.040f, 0.002f),
                new Vector2(0.078f, 0.056f),
                new Vector2(0.052f, 0.038f),
                0.14f, 0.36f, 0.86f, 0.82f);
            mb.AddTaperedBoxOffset(
                new Vector3(0.022f, 0.016f, 0.018f),
                new Vector3(0.046f, 0.008f, 0.038f),
                new Vector2(0.032f, 0.024f),
                new Vector2(0.018f, 0.010f),
                0.56f, 0.10f, 0.90f, 0.38f);
            return mb.ToMesh("Sundry_BenzineRag");
        }

        private static Mesh BuildLeadRationMesh()
        {
            MeshBuilder mb = new MeshBuilder(160, 220);
            // Trapezoidal cast-lead ingot bar with twin stamp ribs.
            mb.AddTaperedBox(new Vector3(0f, 0f, 0f), new Vector2(0.104f, 0.056f), new Vector2(0.080f, 0.038f), 0.036f, 0.08f, 0.18f, 0.92f, 0.82f);
            mb.AddFlatBox(new Vector3(-0.018f, 0.039f, 0f), new Vector3(0.018f, 0.006f, 0.026f), 0.24f, 0.32f, 0.44f, 0.68f);
            mb.AddFlatBox(new Vector3(0.018f, 0.039f, 0f), new Vector3(0.018f, 0.006f, 0.026f), 0.56f, 0.32f, 0.76f, 0.68f);
            return mb.ToMesh("Sundry_LeadRation");
        }

        private static Mesh BuildBoneBurnisherMesh()
        {
            MeshBuilder mb = new MeshBuilder(180, 260);
            // Sleek curved bone-folder tool resting on its spine with beveled blade nose.
            float[] xs = { -0.064f, -0.036f, 0.000f, 0.036f, 0.064f };
            float[] ys = { 0.010f, 0.014f, 0.015f, 0.012f, 0.008f };
            float[] hys = { 0.006f, 0.011f, 0.012f, 0.009f, 0.003f };
            float[] hzs = { 0.014f, 0.018f, 0.016f, 0.011f, 0.004f };
            const int segs = 8;

            int[,] grid = new int[xs.Length, segs + 1];
            for (int r = 0; r < xs.Length; r++)
            {
                float u = r / (float)(xs.Length - 1);
                for (int i = 0; i <= segs; i++)
                {
                    float v = i / (float)segs;
                    float ang = v * Mathf.PI * 2f;
                    float z = Mathf.Cos(ang) * hzs[r];
                    float y = Mathf.Max(0f, ys[r] + Mathf.Sin(ang) * hys[r]);
                    grid[r, i] = mb.AddVertex(new Vector3(xs[r], y, z), new Vector2(u, v));
                }
            }
            for (int r = 0; r < xs.Length - 1; r++)
            {
                for (int i = 0; i < segs; i++)
                {
                    mb.AddQuad(grid[r, i], grid[r + 1, i], grid[r + 1, i + 1], grid[r, i + 1]);
                }
            }
            // End caps.
            int capL = mb.AddVertex(new Vector3(xs[0] - 0.004f, ys[0], 0f), new Vector2(0f, 0.5f));
            int capR = mb.AddVertex(new Vector3(xs[xs.Length - 1] + 0.006f, ys[xs.Length - 1], 0f), new Vector2(1f, 0.5f));
            for (int i = 0; i < segs; i++)
            {
                mb.AddTriangle(capL, grid[0, i], grid[0, i + 1]);
                mb.AddTriangle(capR, grid[xs.Length - 1, i + 1], grid[xs.Length - 1, i]);
            }
            return mb.ToMesh("Sundry_BoneBurnisher");
        }

        private static Mesh BuildSmuggledRagPaperMesh()
        {
            MeshBuilder mb = new MeshBuilder(240, 360);
            const int radial = 14;
            const float radius = 0.022f;
            const float halfLen = 0.056f;

            // Horizontal rolled newsprint scroll resting on tray at y = radius.
            int[] leftRing = new int[radial + 1];
            int[] rightRing = new int[radial + 1];
            for (int i = 0; i <= radial; i++)
            {
                float u = i / (float)radial;
                float ang = u * Mathf.PI * 2f;
                float cy = radius + Mathf.Sin(ang) * radius;
                float cz = Mathf.Cos(ang) * radius;
                leftRing[i] = mb.AddVertex(new Vector3(-halfLen, cy, cz), new Vector2(0.08f, u));
                rightRing[i] = mb.AddVertex(new Vector3(halfLen, cy, cz), new Vector2(0.92f, u));
            }
            for (int i = 0; i < radial; i++)
            {
                mb.AddQuad(leftRing[i], rightRing[i], rightRing[i + 1], leftRing[i + 1]);
            }

            // Cap scroll ends.
            int cL = mb.AddVertex(new Vector3(-halfLen + 0.004f, radius, 0f), new Vector2(0.06f, 0.5f));
            int cR = mb.AddVertex(new Vector3(halfLen - 0.004f, radius, 0f), new Vector2(0.94f, 0.5f));
            for (int i = 0; i < radial; i++)
            {
                mb.AddTriangle(cL, leftRing[i], leftRing[i + 1]);
                mb.AddTriangle(cR, rightRing[i + 1], rightRing[i]);
            }

            // Center wax-twine tie band + ribbon knot ear.
            mb.AddFlatBox(new Vector3(0f, radius, 0f), new Vector3(0.014f, radius * 2.18f, radius * 2.18f), 0.42f, 0.15f, 0.58f, 0.85f);
            mb.AddFlatBox(new Vector3(0.004f, radius * 2.22f, -0.004f), new Vector3(0.018f, 0.008f, 0.016f), 0.44f, 0.80f, 0.62f, 0.96f);
            return mb.ToMesh("Sundry_SmuggledRagPaper");
        }

        private static Mesh BuildPneumaticBribeMesh()
        {
            MeshBuilder mb = new MeshBuilder(280, 420);
            const int radial = 14;
            float[] ys = { 0.000f, 0.012f, 0.016f, 0.044f, 0.052f, 0.080f, 0.084f, 0.096f };
            float[] rs = { 0.024f, 0.026f, 0.021f, 0.021f, 0.025f, 0.021f, 0.026f, 0.022f };
            float[] vs = { 0.04f, 0.16f, 0.22f, 0.48f, 0.55f, 0.80f, 0.86f, 0.96f };

            mb.AddLatheProfile(ys, rs, vs, radial, 0.12f, 0.88f);
            mb.AddBottomCap(ys[0], rs[0], rs[0], 0f, radial, 0.5f, 0.04f);
            mb.AddTopCap(ys[ys.Length - 1], rs[rs.Length - 1], rs[rs.Length - 1], 0f, radial, 0.5f, 0.96f);
            return mb.ToMesh("Sundry_PneumaticBribe");
        }

        private static Mesh BuildBloodTallowTaperMesh()
        {
            MeshBuilder mb = new MeshBuilder(300, 460);
            const int radial = 14;
            float[] ys = { 0.000f, 0.014f, 0.036f, 0.068f, 0.088f, 0.096f, 0.104f };
            float[] rs = { 0.030f, 0.026f, 0.022f, 0.019f, 0.021f, 0.018f, 0.005f };
            float[] vs = { 0.04f, 0.18f, 0.38f, 0.66f, 0.82f, 0.88f, 0.96f };

            int[,] grid = new int[ys.Length, radial + 1];
            for (int r = 0; r < ys.Length; r++)
            {
                for (int i = 0; i <= radial; i++)
                {
                    float u = i / (float)radial;
                    float ang = u * Mathf.PI * 2f;
                    // Melted wax drip lobes around upper collar and base flare.
                    float drip = (r == 4 || r == 1) ? (1f + 0.12f * Mathf.Sin(ang * 5f + r)) : 1f;
                    grid[r, i] = mb.AddVertex(
                        new Vector3(Mathf.Cos(ang) * rs[r] * drip, ys[r], Mathf.Sin(ang) * rs[r] * drip),
                        new Vector2(u, vs[r]));
                }
            }
            for (int r = 0; r < ys.Length - 1; r++)
            {
                for (int i = 0; i < radial; i++)
                {
                    mb.AddQuad(grid[r, i], grid[r + 1, i], grid[r + 1, i + 1], grid[r, i + 1]);
                }
            }
            mb.AddBottomCap(ys[0], rs[0], rs[0], 0f, radial, 0.5f, 0.04f);
            mb.AddTopCap(ys[ys.Length - 1], rs[ys.Length - 1], rs[ys.Length - 1], 0f, radial, 0.5f, 0.96f);

            // Angled wick nib protruding from top well.
            mb.AddTaperedBoxOffset(
                new Vector3(0f, 0.095f, 0f),
                new Vector3(0.004f, 0.118f, -0.002f),
                new Vector2(0.0045f, 0.0045f),
                new Vector2(0.0022f, 0.0022f),
                0.46f, 0.88f, 0.54f, 0.99f);
            return mb.ToMesh("Sundry_BloodTallowTaper");
        }

        private static Mesh BuildRosinChalkMesh()
        {
            MeshBuilder mb = new MeshBuilder(200, 300);
            const int radial = 6;
            float[] ys = { 0.000f, 0.006f, 0.024f, 0.042f, 0.048f };
            float[] rs = { 0.030f, 0.034f, 0.030f, 0.033f, 0.027f };
            float[] vs = { 0.06f, 0.18f, 0.50f, 0.82f, 0.94f };

            mb.AddLatheProfile(ys, rs, vs, radial, 0.08f, 0.92f);
            mb.AddBottomCap(ys[0], rs[0], rs[0], 0f, radial, 0.5f, 0.06f);
            mb.AddTopCap(ys[ys.Length - 1], rs[rs.Length - 1], rs[rs.Length - 1], 0f, radial, 0.5f, 0.94f);
            return mb.ToMesh("Sundry_RosinChalk");
        }

        // -----------------------------------------------------------------
        // Internal Outward-Winding Mesh Accumulator
        // -----------------------------------------------------------------

        private sealed class MeshBuilder
        {
            private readonly List<Vector3> _verts;
            private readonly List<Vector2> _uvs;
            private readonly List<int> _tris;

            public MeshBuilder(int vertCapacity, int triCapacity)
            {
                _verts = new List<Vector3>(vertCapacity);
                _uvs = new List<Vector2>(vertCapacity);
                _tris = new List<int>(triCapacity);
            }

            public int AddVertex(Vector3 pos, Vector2 uv)
            {
                int idx = _verts.Count;
                _verts.Add(pos);
                _uvs.Add(uv);
                return idx;
            }

            public void AddTriangle(int a, int b, int c)
            {
                Vector3 v0 = _verts[a];
                Vector3 v1 = _verts[b];
                Vector3 v2 = _verts[c];
                Vector3 cross = Vector3.Cross(v1 - v0, v2 - v0);
                if (cross.sqrMagnitude <= DegenerateAreaEpsSq) return;
                _tris.Add(a);
                _tris.Add(b);
                _tris.Add(c);
            }

            public void AddQuad(int a, int b, int c, int d)
            {
                AddTriangle(a, b, c);
                AddTriangle(a, c, d);
            }

            public void AddBottomCap(float y, float rx, float rz, float zOffset, int radial, float cu, float cv)
            {
                int center = AddVertex(new Vector3(0f, y, zOffset), new Vector2(cu, cv));
                int[] ring = new int[radial];
                for (int i = 0; i < radial; i++)
                {
                    float ang = (i / (float)radial) * Mathf.PI * 2f;
                    ring[i] = AddVertex(
                        new Vector3(Mathf.Cos(ang) * rx, y, Mathf.Sin(ang) * rz + zOffset),
                        new Vector2(cu + Mathf.Cos(ang) * 0.1f, cv));
                }
                for (int i = 0; i < radial; i++)
                {
                    int next = (i + 1) % radial;
                    // Downward normal (-Y) in Unity LH coordinates.
                    AddTriangle(center, ring[i], ring[next]);
                }
            }

            public void AddTopCap(float y, float rx, float rz, float zOffset, int radial, float cu, float cv)
            {
                int center = AddVertex(new Vector3(0f, y, zOffset), new Vector2(cu, cv));
                int[] ring = new int[radial];
                for (int i = 0; i < radial; i++)
                {
                    float ang = (i / (float)radial) * Mathf.PI * 2f;
                    ring[i] = AddVertex(
                        new Vector3(Mathf.Cos(ang) * rx, y, Mathf.Sin(ang) * rz + zOffset),
                        new Vector2(cu + Mathf.Cos(ang) * 0.1f, cv));
                }
                for (int i = 0; i < radial; i++)
                {
                    int next = (i + 1) % radial;
                    // Upward normal (+Y) in Unity LH coordinates.
                    AddTriangle(center, ring[next], ring[i]);
                }
            }

            public void AddLatheProfile(float[] ys, float[] rs, float[] vs, int radial, float uMin, float uMax)
            {
                AddLatheProfileElliptical(ys, rs, rs, 1f, 1f, vs, radial, uMin, uMax);
            }

            public void AddLatheProfileElliptical(
                float[] ys,
                float[] rxs,
                float[] rzs,
                float scaleX,
                float scaleZ,
                float[] vs,
                int radial,
                float uMin,
                float uMax)
            {
                int rings = ys.Length;
                int[,] grid = new int[rings, radial + 1];
                for (int r = 0; r < rings; r++)
                {
                    for (int i = 0; i <= radial; i++)
                    {
                        float t = i / (float)radial;
                        float ang = t * Mathf.PI * 2f;
                        grid[r, i] = AddVertex(
                            new Vector3(Mathf.Cos(ang) * rxs[r] * scaleX, ys[r], Mathf.Sin(ang) * rzs[r] * scaleZ),
                            new Vector2(Mathf.Lerp(uMin, uMax, t), vs[r]));
                    }
                }
                for (int r = 0; r < rings - 1; r++)
                {
                    for (int i = 0; i < radial; i++)
                    {
                        // Outward radial normal in Unity LH coordinates when angle increases from +X toward +Z.
                        AddQuad(grid[r, i], grid[r + 1, i], grid[r + 1, i + 1], grid[r, i + 1]);
                    }
                }
            }

            public void AddFlatBox(Vector3 center, Vector3 size, float u0, float v0, float u1, float v1)
            {
                Vector3 h = size * 0.5f;
                Vector3 p000 = center + new Vector3(-h.x, -h.y, -h.z);
                Vector3 p100 = center + new Vector3(h.x, -h.y, -h.z);
                Vector3 p110 = center + new Vector3(h.x, h.y, -h.z);
                Vector3 p010 = center + new Vector3(-h.x, h.y, -h.z);
                Vector3 p001 = center + new Vector3(-h.x, -h.y, h.z);
                Vector3 p101 = center + new Vector3(h.x, -h.y, h.z);
                Vector3 p111 = center + new Vector3(h.x, h.y, h.z);
                Vector3 p011 = center + new Vector3(-h.x, h.y, h.z);

                AddFlatFace(p000, p010, p110, p100, u0, v0, u1, v1); // -Z front
                AddFlatFace(p101, p111, p011, p001, u0, v0, u1, v1); // +Z back
                AddFlatFace(p001, p011, p010, p000, u0, v0, u1, v1); // -X left
                AddFlatFace(p100, p110, p111, p101, u0, v0, u1, v1); // +X right
                AddFlatFace(p010, p011, p111, p110, u0, v0, u1, v1); // +Y top
                AddFlatFace(p001, p000, p100, p101, u0, v0, u1, v1); // -Y bottom
            }

            public void AddTaperedBox(Vector3 baseCenter, Vector2 baseSize, Vector2 topSize, float height, float u0, float v0, float u1, float v1)
            {
                AddTaperedBoxOffset(baseCenter, baseCenter + new Vector3(0f, height, 0f), baseSize, topSize, u0, v0, u1, v1);
            }

            public void AddTaperedBoxOffset(
                Vector3 baseCenter,
                Vector3 topCenter,
                Vector2 baseSize,
                Vector2 topSize,
                float u0,
                float v0,
                float u1,
                float v1)
            {
                Vector2 hb = baseSize * 0.5f;
                Vector2 ht = topSize * 0.5f;
                Vector3 p000 = baseCenter + new Vector3(-hb.x, 0f, -hb.y);
                Vector3 p100 = baseCenter + new Vector3(hb.x, 0f, -hb.y);
                Vector3 p101 = baseCenter + new Vector3(hb.x, 0f, hb.y);
                Vector3 p001 = baseCenter + new Vector3(-hb.x, 0f, hb.y);

                Vector3 p010 = topCenter + new Vector3(-ht.x, 0f, -ht.y);
                Vector3 p110 = topCenter + new Vector3(ht.x, 0f, -ht.y);
                Vector3 p111 = topCenter + new Vector3(ht.x, 0f, ht.y);
                Vector3 p011 = topCenter + new Vector3(-ht.x, 0f, ht.y);

                AddFlatFace(p000, p010, p110, p100, u0, v0, u1, v1); // -Z
                AddFlatFace(p101, p111, p011, p001, u0, v0, u1, v1); // +Z
                AddFlatFace(p001, p011, p010, p000, u0, v0, u1, v1); // -X
                AddFlatFace(p100, p110, p111, p101, u0, v0, u1, v1); // +X
                AddFlatFace(p010, p011, p111, p110, u0, v0, u1, v1); // +Y
                AddFlatFace(p001, p000, p100, p101, u0, v0, u1, v1); // -Y
            }

            public void AddFlatTetraOrWedge(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float u0, float v0, float u1, float v1)
            {
                Vector3 centroid = (a + b + c + d) * 0.25f;
                AddOutwardTri(a, b, c, centroid, u0, v0, u1, v1);
                AddOutwardTri(a, c, d, centroid, u0, v0, u1, v1);
                AddOutwardTri(a, d, b, centroid, u0, v0, u1, v1);
                AddOutwardTri(b, d, c, centroid, u0, v0, u1, v1);
            }

            private void AddOutwardTri(Vector3 a, Vector3 b, Vector3 c, Vector3 centroid, float u0, float v0, float u1, float v1)
            {
                Vector3 n = Vector3.Cross(b - a, c - a);
                Vector3 triCenter = (a + b + c) / 3f;
                if (Vector3.Dot(n, triCenter - centroid) < 0f)
                {
                    Vector3 tmp = b;
                    b = c;
                    c = tmp;
                }
                int ia = AddVertex(a, new Vector2(u0, v0));
                int ib = AddVertex(b, new Vector2(u1, v0));
                int ic = AddVertex(c, new Vector2((u0 + u1) * 0.5f, v1));
                AddTriangle(ia, ib, ic);
            }

            private void AddFlatFace(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float u0, float v0, float u1, float v1)
            {
                int ia = AddVertex(a, new Vector2(u0, v0));
                int ib = AddVertex(b, new Vector2(u0, v1));
                int ic = AddVertex(c, new Vector2(u1, v1));
                int id = AddVertex(d, new Vector2(u1, v0));
                AddQuad(ia, ib, ic, id);
            }

            public void MirrorX()
            {
                for (int i = 0; i < _verts.Count; i++)
                {
                    Vector3 v = _verts[i];
                    v.x = -v.x;
                    _verts[i] = v;

                    Vector2 uv = _uvs[i];
                    uv.x = 1f - uv.x;
                    _uvs[i] = uv;
                }
                for (int i = 0; i < _tris.Count; i += 3)
                {
                    int tmp = _tris[i + 1];
                    _tris[i + 1] = _tris[i + 2];
                    _tris[i + 2] = tmp;
                }
            }

            public Mesh ToMesh(string meshName)
            {
                // Verify positive signed volume on closed geometry; flip globally only if winding ever turned inside-out.
                double signedVol6 = 0.0;
                for (int i = 0; i < _tris.Count; i += 3)
                {
                    Vector3 v0 = _verts[_tris[i]];
                    Vector3 v1 = _verts[_tris[i + 1]];
                    Vector3 v2 = _verts[_tris[i + 2]];
                    signedVol6 += Vector3.Dot(v0, Vector3.Cross(v1, v2));
                }
                if (signedVol6 < 0.0)
                {
                    for (int i = 0; i < _tris.Count; i += 3)
                    {
                        int tmp = _tris[i + 1];
                        _tris[i + 1] = _tris[i + 2];
                        _tris[i + 2] = tmp;
                    }
                }

                Mesh mesh = new Mesh();
                mesh.name = meshName;
                mesh.SetVertices(_verts);
                mesh.SetUVs(0, _uvs);
                mesh.SetTriangles(_tris, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        private static string CompactKey(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            char[] buf = new char[raw.Length];
            int len = 0;
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (c == '_' || c == '-' || c == ' ' || c == '.') continue;
                if (c >= 'A' && c <= 'Z') c = (char)(c + 32);
                buf[len++] = c;
            }
            return new string(buf, 0, len);
        }
    }
}
