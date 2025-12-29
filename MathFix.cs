using Microsoft.Xna.Framework;
using Spine;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Luxcinder
{
    internal static class MathFix
    {
        public static float AngleTo(this Vector2 origin, Vector2 target)
        {
            var result = Math.Atan2(target.Y, target.X) - Math.Atan2(origin.Y, origin.X);
            if (result < -Math.PI)
            {
                result += MathUtils.PI2;
            }
            else if (result > Math.PI)
            {
                result -= MathUtils.PI2;
            }
            return (float)result;
        }

        public static float AngleFrom(this Vector2 target, Vector2 origin)
        {
            return AngleTo(origin, target);
        }
    }
}
