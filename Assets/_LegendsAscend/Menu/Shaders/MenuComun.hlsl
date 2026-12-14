#ifndef LA_MENU_COMUN
#define LA_MENU_COMUN

float MenuHash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float MenuRuido(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(MenuHash(i), MenuHash(i + float2(1, 0)), f.x),
                lerp(MenuHash(i + float2(0, 1)), MenuHash(i + float2(1, 1)), f.x), f.y);
}

float MenuFbm(float2 p)
{
    float v = 0, a = 0.5;
    for (int o = 0; o < 5; o++)
    {
        v += a * MenuRuido(p);
        p = p * 2.03 + float2(17.1, 9.7);
        a *= 0.5;
    }
    return v;
}

#endif
