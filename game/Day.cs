// プレイ時間に合わせて進む一日: 夜明け → 昼 → 午後 → 夕焼け → 青い時間 → (また夜明け)。
// 光の向きと色、空の環境光、ホリゾントの色、奥の壁の太陽 (青い時間は月) を、時刻の鍵の間で補間する。
// 遊ぶ面の読みやすさを保つため、青い時間でも黒いトゲと文字が読める明るさに止める。

using System;
using System.Collections.Generic;
using Lub;
using Lubx;

public readonly record struct DayKey(
    float T,
    Vec3 LightDir, Vec3 LightColor, float LightIntensity,
    Vec3 SkyTop, Vec3 SkyBottom, float SkyIntensity,
    Vec3 Paper,
    Vec3 SunPos, Vec3 SunColor, float SunSize);

public static class Day
{
    // 一日の長さ (秒)。これを過ぎるとまた夜明けに戻る。
    public const float Length = 200.0f;
    // 題名の画面の時刻 (夜明け)。始めた直後と同じ時刻にして、色が飛ばないようにする。
    public const float TitleTime = 0.0f;

    static List<DayKey> keys = new List<DayKey>
    {
        // 夜明け: 左の低い桃色の光
        new DayKey(0.0f, new Vec3(-0.9f, 0.45f, -0.5f), new Vec3(1.0f, 0.78f, 0.64f), 1.9f,
            new Vec3(0.78f, 0.82f, 1.0f), new Vec3(1.0f, 0.86f, 0.82f), 0.95f,
            new Vec3(1.0f, 0.93f, 0.9f), new Vec3(-6.5f, 3.0f, 7.3f), new Vec3(1.8f, 1.2f, 0.95f), 1.6f),
        // 昼: 高い白い光
        new DayKey(30.0f, new Vec3(-0.45f, 1.0f, -0.6f), new Vec3(1.0f, 0.97f, 0.92f), 2.2f,
            new Vec3(0.95f, 0.96f, 1.0f), new Vec3(0.98f, 0.93f, 0.86f), 1.0f,
            new Vec3(1.0f, 1.0f, 1.0f), new Vec3(-4.0f, 12.0f, 7.3f), new Vec3(1.6f, 1.55f, 1.4f), 1.2f),
        // 午後: 右へ傾いた暖かい光
        new DayKey(75.0f, new Vec3(0.45f, 0.9f, -0.6f), new Vec3(1.0f, 0.9f, 0.76f), 2.2f,
            new Vec3(0.95f, 0.93f, 0.95f), new Vec3(1.0f, 0.9f, 0.78f), 1.0f,
            new Vec3(1.0f, 0.96f, 0.9f), new Vec3(4.5f, 11.0f, 7.3f), new Vec3(1.8f, 1.5f, 1.1f), 1.3f),
        // 夕焼け: 右の低い橙の光と、長い影
        new DayKey(120.0f, new Vec3(0.9f, 0.35f, -0.5f), new Vec3(1.0f, 0.6f, 0.4f), 2.0f,
            new Vec3(0.78f, 0.66f, 0.88f), new Vec3(1.0f, 0.76f, 0.6f), 0.9f,
            new Vec3(1.0f, 0.82f, 0.7f), new Vec3(6.5f, 2.8f, 7.3f), new Vec3(2.2f, 1.1f, 0.6f), 2.0f),
        // 青い時間: 青い月明かり
        new DayKey(160.0f, new Vec3(0.5f, 0.8f, -0.6f), new Vec3(0.62f, 0.68f, 1.0f), 1.3f,
            new Vec3(0.55f, 0.6f, 0.85f), new Vec3(0.62f, 0.58f, 0.72f), 0.95f,
            new Vec3(0.66f, 0.7f, 0.88f), new Vec3(-5.0f, 11.5f, 7.3f), new Vec3(1.3f, 1.35f, 1.6f), 0.9f),
    };

    static float Smooth(float t) => t * t * (3.0f - 2.0f * t);

    static Vec3 Mix(Vec3 a, Vec3 b, float t) => a.Lerp(b, t);

    // 時刻 t (秒) の様子。鍵の間を滑らかにつなぎ、最後の鍵から最初の鍵 (次の夜明け) へ戻る。
    public static DayKey At(float t)
    {
        float u = t % Length;
        int n = keys.Count;
        for (int i = 0; i < n; i++)
        {
            var a = keys[i];
            var b = i + 1 < n ? keys[i + 1] : keys[0];
            float tb = i + 1 < n ? b.T : Length;
            if (u >= a.T && u < tb)
            {
                float k = Smooth((u - a.T) / (tb - a.T));
                // 太陽は夕焼けで沈み、月は別の所から昇るので、入れ替わる所では一度小さく沈めてから次を出す
                bool swap = i == 3 || i == 4;
                var sun = swap ? (k < 0.5f ? a.SunPos : b.SunPos) : Mix(a.SunPos, b.SunPos, k);
                float size = swap ? (k < 0.5f ? a.SunSize * (1.0f - 2.0f * k) : b.SunSize * (2.0f * k - 1.0f)) : a.SunSize + (b.SunSize - a.SunSize) * k;
                return new DayKey(u,
                    Mix(a.LightDir, b.LightDir, k).Normalize(), Mix(a.LightColor, b.LightColor, k), a.LightIntensity + (b.LightIntensity - a.LightIntensity) * k,
                    Mix(a.SkyTop, b.SkyTop, k), Mix(a.SkyBottom, b.SkyBottom, k), a.SkyIntensity + (b.SkyIntensity - a.SkyIntensity) * k,
                    Mix(a.Paper, b.Paper, k),
                    sun, Mix(a.SunColor, b.SunColor, k), size);
            }
        }
        return keys[0];
    }
}
