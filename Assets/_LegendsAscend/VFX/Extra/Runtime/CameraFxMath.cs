using System;
namespace LegendsAscend.Vfx.Extra
{
    public static class CameraFxMath
    {
        // Preserve replacement writes from other camera controllers.
        public static float RestoreFov(float current,float lastWritten,float applied)
            => Math.Abs(current-lastWritten)<.0001f?current-applied:current;
        public static float Punch(float age,float amplitude)
            => age<0 || age>=1?0:(float)(Math.Sin(age*Math.PI*2)*Math.Exp(-age*3)*amplitude);
    }
}
