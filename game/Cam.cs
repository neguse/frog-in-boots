// カメラ。遊ぶ時、題名、死んだ瞬間、ゲームオーバーの 4 つのカメラを、割合でつなぐ。
//
// - 遊ぶ時: 横幅の全体を写したまま、近く低く広角に構えて遠近を強め、カエルの左右に合わせて少し回り込む。
// - 題名: カエルに寄り、周りをゆっくり回り込む。
// - 死んだ瞬間: ぶつかった点に寄り、少し傾けて止める。
// - ゲームオーバー: 舞台の周りをゆっくり回る。

using System;
using System.Collections.Generic;
using Lub;
using Lubx;

public static class Cam
{
    public static float TitleK;
    public static float DeathK;
    public static float OverK;
    public static Vec3 HitAt = new Vec3(0, 0, 0);
    public static float Time;
    static float sway;

    // 開発用: TTH_CAM=ex,ey,ez,tx,ty,tz,fov でカメラを置き換える (モデルを寄って見る)。
    static List<float>? devCam;
    static bool devCamRead;

    static Vec3 RotY(Vec3 v, float a)
    {
        float c = (float)Math.Cos(a);
        float s = (float)Math.Sin(a);
        return new Vec3(v.X * c + v.Z * s, v.Y, -v.X * s + v.Z * c);
    }

    public static void Update(float dt, float frogX)
    {
        Time = Time + dt;
        sway = sway + (frogX * 0.3f - sway) * Math.Min(1.0f, dt * 2.5f);
    }

    public static Camera Make(float frogX, float frogY)
    {
        if (!devCamRead)
        {
            devCamRead = true;
            var env = Environment.GetEnvironmentVariable("TTH_CAM");
            if (env != null && env != "")
            {
                devCam = new List<float>();
                foreach (var v in env.Split(','))
                    devCam.Add(float.Parse(v));
            }
        }
        if (devCam != null)
        {
            var d = devCam;
            return new Camera { Eye = new Vec3(d[0], d[1], d[2]), Target = new Vec3(d[3], d[4], d[5]), Fov = d[6], Near = 0.1f, Far = 120.0f };
        }

        // 遊ぶ時
        float lift = MathUtil.Clamp((frogY - 3.0f) * 0.1f, 0.0f, 0.6f);
        var eye = new Vec3(sway, 7.0f + lift, -21.8f);
        var target = new Vec3(sway * 0.25f, 5.55f + lift * 0.5f, 0.0f);
        float fov = 41.0f;
        var up = new Vec3(0.0f, 1.0f, 0.0f);

        // 題名: カエルの周りをゆっくり回り込む
        if (TitleK > 0.0f)
        {
            var focus = new Vec3(frogX + 0.3f, 2.5f, 0.0f);
            float a = 0.38f * (float)Math.Sin(Time * 0.35f);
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
            var oEye = center + RotY(new Vec3(0.0f, 4.5f, -19.0f), (float)Math.Sin(a) * 0.6f);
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
            up = new Vec3((float)Math.Sin(roll), (float)Math.Cos(roll), 0.0f);
        }

        // 続けて踏んだ時の寄り
        var pull = (Stage.ZoomFocus - target) * Math.Min(1.0f, Stage.ZoomPunch * 2.5f);
        pull = new Vec3(pull.X, pull.Y, 0.0f);
        eye = eye + pull;
        target = target + pull;
        return new Camera { Eye = eye + Stage.Shake, Target = target + Stage.Shake, Up = up, Fov = fov * (1.0f - Stage.ZoomPunch), Near = 0.5f, Far = 120.0f };
    }
}
