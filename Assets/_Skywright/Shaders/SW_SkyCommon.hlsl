// 破顶洞口的形状：极角 a 上的边界半径倍数（和 C# 的 SkyBreak.Edge 完全一致，改一处要改两处）
#ifndef SW_SKY_COMMON
#define SW_SKY_COMMON
float SW_Edge(float a)
{
    return 1.0 + 0.09 * sin(5.0 * a + 1.3) + 0.05 * sin(11.0 * a + 0.4) + 0.02 * sin(23.0 * a + 2.1) + 0.008 * sin(41.0 * a + 0.7);
}
// 洞口坐标：p = 天花板平面上相对洞中心的 (x, z)；返回 r / 边界半径（< 1 在洞里）
float SW_HoleK(float2 p, float radius, float open)
{
    float a = atan2(p.y, p.x);
    return length(p) / max(1e-4, radius * open * SW_Edge(a));
}
float SW_Hash(float n) { return frac(sin(n * 127.1) * 43758.5453); }
#endif
