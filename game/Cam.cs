// カメラ。遊ぶ時、題名、死んだ瞬間、ゲームオーバーの 4 つのカメラを、割合でつなぐ。
//
// - 遊ぶ時: 左右が袖の塔まで写るところまで寄り、カエルの左右に合わせて少し回り込む。
//   寄ると天井が写らない縦横比では、カエルの頭が画面の上の端に近づいたら、天井のトゲまで写る全体へ引く。
//   縦画面では、寄りと全体が同じ絵になる。
// - 題名: カエルに寄り、周りをゆっくり回り込む。
// - 死んだ瞬間: ぶつかった点に寄り、少し傾けて止める。
// - ゲームオーバー: 舞台の周りをゆっくり回る。

using Lub;
using Lubx;

static class Cam
{
    public static float TitleK = 0;
    public static float DeathK = 0;
    public static float OverK = 0;
    public static Vec3 HitAt = new Vec3(0, 0, 0);
    public static float Time = 0;
    static float sway = 0;

    // 遊ぶ時の全体の構え: この距離と画角で、床の下から天井のトゲの上の得点までが写る。
    const float FullDist = 21.8f;
    const float FullFov = 41.0f;
    const float FullCenterY = 5.55f;
    // 遊ぶ時の寄りの構え: 左右は袖の塔の外側の面まで、下は床の手前の縁まで。
    const float NearHalfW = 5.6f;
    const float NearFov = 30.0f;
    const float NearBottomY = -0.5f;
    // 寄りの構えになる、写す高さの下限。これより低く写す縦横比では、寄りの画角と下の端のまま、さらに寄る。
    const float NearH = 6.0f;
    // 寄りから全体へ引いている割合 (0 = 寄り、1 = 全体)。
    static float wide = 0;

    static float Radians(float deg) => deg * Math.PI / 180.0f;

    // 全体の構えで写る高さ (遊ぶ面の奥行きの位置で測る)。
    static float FullH() => 2.0f * FullDist * Math.Tan(Radians(FullFov * 0.5f));

    // 寄りの構えで写る高さ。窓が縦長なら全体と同じになる。
    static float NearViewH()
    {
        var (w, h) = Gfx.Size();
        return Math.Min(FullH(), 2.0f * NearHalfW * h / Math.Max(w, 1));
    }

    // 写す高さが寄りの下限から全体までのどこにあるか (0 = 寄り、1 = 全体)。画角と下の端は、これで決める。
    static float Openness(float viewH) => Math.Clamp((viewH - NearH) / (FullH() - NearH), 0.0f, 1.0f);

    static float BottomY(float viewH) => NearBottomY + (FullCenterY - FullH() * 0.5f - NearBottomY) * Openness(viewH);

    // 開発用: TTH_CAM=ex,ey,ez,tx,ty,tz,fov でカメラを置き換える (モデルを寄って見る)。
    static List<float>? devCam = null;
    static bool devCamRead = false;

    static Vec3 RotY(Vec3 v, float a)
    {
        float c = Math.Cos(a);
        float s = Math.Sin(a);
        return new Vec3(v.X * c + v.Z * s, v.Y, -v.X * s + v.Z * c);
    }

    // headY はカエルの頭の高さ。
    public static void Update(float dt, float frogX, float headY)
    {
        Time = Time + dt;
        sway = sway + (frogX * 0.3f - sway) * Math.Min(1.0f, dt * 2.5f);

        // 頭が寄りの画面の上の端に近づいたら全体へ引く。引くのは速く、寄るのはゆっくり。
        // 跳ぶ先の点線が上へ切れないよう、跳ぶ高さの分だけ手前から引き始める。地面から跳ぶだけでは引かない。
        float nearH = NearViewH();
        float from = Math.Max(BottomY(nearH) + nearH - 3.2f, 2.6f);
        float t = Math.Clamp((headY - from) / 2.5f, 0.0f, 1.0f);
        float want = t * t * (3.0f - 2.0f * t);
        wide = wide + (want - wide) * Math.Min(1.0f, dt * (want > wide ? 6.0f : 2.0f));
    }

    public static Camera Make(float frogX, float frogY)
    {
        if (!devCamRead)
        {
            devCamRead = true;
            if (Args.Value("cam") is { } env && env != "")
            {
                List<float> dc = [];
                devCam = dc;
                // TODO(tcs): this is no TinyC#: foreach over 
                // TODO(tcs): 'x' is a number now: compare it with s.ByteAt(at) or s.CodeAt(at), or write "x"
                foreach (var v in env.Split(','))
                    dc.Add(v.ToFloatOrNull() ?? 0);
            }
        }
        if (devCam is { } d)
        {
            return new Camera
            {
                Eye = new Vec3(d[0], d[1], d[2]),
                Target = new Vec3(d[3], d[4], d[5]),
                Fov = MathUtil.Radians(d[6]),
                Near = 0.1f,
                Far = 120.0f,
            };
        }

        // 遊ぶ時
        float lift = Math.Clamp((frogY - 3.0f) * 0.1f, 0.0f, 0.6f);
        float nearH = NearViewH();
        float viewH = nearH + (FullH() - nearH) * wide;
        float fov = NearFov + (FullFov - NearFov) * Openness(viewH);
        float dist = viewH * 0.5f / Math.Tan(Radians(fov * 0.5f));
        float centerY = BottomY(viewH) + viewH * 0.5f;
        float near = dist / FullDist;
        var eye = new Vec3(sway * near, centerY + 1.45f * near + lift, -dist);
        var target = new Vec3(sway * 0.25f, centerY + lift * 0.5f, 0.0f);
        var up = new Vec3(0.0f, 1.0f, 0.0f);

        // 題名: カエルの周りをゆっくり回り込む
        if (TitleK > 0.0f)
        {
            var focus = new Vec3(frogX + 0.3f, 2.5f, 0.0f);
            float a = 0.38f * Math.Sin(Time * 0.35f);
            var tEye = focus + RotY(new Vec3(0.2f, 0.9f, -13.5f), a);
            eye = eye.Lerp(tEye, TitleK);
            target = target.Lerp(focus, TitleK);
            fov = fov + (30.0f - fov) * TitleK;
        }

        // ゲームオーバー: 舞台の周りをゆっくり回る
        if (OverK > 0.0f)
        {
            var center = new Vec3(0.0f, 3.2f, 1.0f);
            float a = -0.55f + 0.08f * Time;
            var oEye = center + RotY(new Vec3(0.0f, 4.5f, -19.0f), Math.Sin(a) * 0.6f);
            eye = eye.Lerp(oEye, OverK);
            target = target.Lerp(center, OverK);
            fov = fov + (40.0f - fov) * OverK;
        }

        // 死んだ瞬間: ぶつかった点に寄り、少し傾けて止める
        if (DeathK > 0.0f)
        {
            var dEye = HitAt + RotY(new Vec3(0.0f, 1.1f, -6.8f), 0.3f);
            eye = eye.Lerp(dEye, DeathK);
            target = target.Lerp(HitAt, DeathK);
            fov = fov + (34.0f - fov) * DeathK;
            float roll = 0.14f * DeathK;
            up = new Vec3(Math.Sin(roll), Math.Cos(roll), 0.0f);
        }

        // 続けて踏んだ時の寄り
        var pull = (Stage.ZoomFocus - target) * Math.Min(1.0f, Stage.ZoomPunch * 2.5f);
        pull = new Vec3(pull.X, pull.Y, 0.0f);
        eye = eye + pull;
        target = target + pull;
        return new Camera
        {
            Eye = eye + Stage.Shake,
            Target = target + Stage.Shake,
            Up = up,
            Fov = MathUtil.Radians(fov * (1.0f - Stage.ZoomPunch)),
            Near = 0.5f,
            Far = 120.0f,
        };
    }
}
