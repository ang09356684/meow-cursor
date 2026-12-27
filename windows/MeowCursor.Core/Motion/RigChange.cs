using System.Numerics;

namespace MeowCursor.Core.Motion;

/// <summary>
/// How different two pictures of the same cat are, without drawing them. A cat that sits or sleeps hardly moves, and a
/// picture that looks like the last one does not have to be drawn. Only the Windows version has this.
/// </summary>
public static class RigChange
{
    // How far the outermost points of a part are from its middle, in units: turning by one radian moves them this much.
    private const float HeadReach = 0.30f, EyeHeight = 0.062f, MouthHeight = 0.036f, GirthReach = 0.10f, LegReach = 0.08f, NeckReach = 0.20f, BellReach = 0.06f;

    // Where the shader switches to another drawing of the eyes and the mouth.
    private const float ClosedEye = 0.22f, OpenMouth = 0.08f, Yes = 0.5f, HasBell = 1.5f;

    /// <summary>How far the part that moved most is from where it was, in units. Infinite when something else changed, for example a colour.</summary>
    public static float Between(Rig a, Rig b)
    {
        ReadOnlySpan<Vector4> u = a.AllUniforms, v = b.AllUniforms;
        if (IsAnotherPicture(u, v)) return float.PositiveInfinity;
        float most = 0;
        void See(float moved) => most = Math.Max(most, moved);

        // Spine, head, legs, tail: joints with a thickness. Ears: only points.
        for (var i = 6; i < 52; i++)
        {
            if (i is (> 9 and < 14) or (> 33 and < 46)) continue;
            See((a.InWorld(i) - b.InWorld(i)).Length() + Math.Abs(u[i].W - v[i].W));
        }
        float head = u[52].X, eye = u[52].Y;
        for (var i = 10; i <= 12; i++) See((a.Turned(i) - b.Turned(i)).Length() * HeadReach * head);
        if (u[5].W >= ClosedEye || v[5].W >= ClosedEye) See(Math.Abs(u[5].W - v[5].W) * EyeHeight * eye);
        See(new Vector2(u[13].X - v[13].X, u[13].Y - v[13].Y).Length() * eye);
        See(Math.Abs(u[11].W - v[11].W) * MouthHeight);
        See(Math.Abs(u[52].X - v[52].X) * HeadReach);
        See(Math.Abs(u[52].Y - v[52].Y) * EyeHeight);
        See(Math.Abs(u[52].W - v[52].W) * LegReach);
        See(Math.Abs(u[53].Y - v[53].Y) * HeadReach);
        See(Math.Abs(u[53].Z - v[53].Z) * GirthReach);
        if (u[55].W > Yes)
        {
            // The collar lies on the body, which was looked at above, so only its own place and size are left.
            See((a.InWorld(56) - b.InWorld(56)).Length() + Math.Abs(u[56].W - v[56].W));
            See((a.Turned(57) - b.Turned(57)).Length() * NeckReach + Math.Abs(u[57].W - v[57].W) + Math.Abs(u[59].W - v[59].W));
        }
        if (u[55].W > HasBell)
        {
            See((a.InWorld(58) - b.InWorld(58)).Length() + Math.Abs(u[58].W - v[58].W));
            See((a.Turned(59) - b.Turned(59)).Length() * BellReach);
        }
        return float.IsFinite(most) ? most : float.PositiveInfinity;
    }

    private static bool IsAnotherPicture(ReadOnlySpan<Vector4> u, ReadOnlySpan<Vector4> v)
    {
        // The eyes of a dizzy cat turn all the time.
        if (u[13].Z > Yes || v[13].Z > Yes) return true;
        if (u[0] with { W = 0 } != v[0] with { W = 0 } || u[1] != v[1]) return true;                        // size and camera
        if (u[2].W != v[2].W || u[3].W != v[3].W || u[4].W != v[4].W) return true;                        // outline and shadow
        if (u[10].W > Yes != v[10].W > Yes) return true;                                                  // happy eyes
        if (u[5].W < ClosedEye != v[5].W < ClosedEye || u[11].W > OpenMouth != v[11].W > OpenMouth) return true;
        for (var i = 42; i < 46; i++)
            if (u[i] != v[i]) return true;                                                                // colours
        return u[54] != v[54] || u[55] != v[55] || u[61] != v[61];                                        // the other eye, collar, bell
    }
}
