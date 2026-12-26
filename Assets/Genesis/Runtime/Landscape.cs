using UnityEngine;

namespace Genesis
{
    public sealed partial class Campaign
    {
        internal float RiverCenter(float z)
        {
            float v=z/Half;
            float phase=(Noise(7,23,Seed,.025f)-.5f)*1.35f;
            return 23*Mathf.Sin(v*4.4f+phase)+7*Mathf.Sin(v*9.6f+.35f+phase*.7f)+
                (Noise(13,z,Seed+1841,.032f)-.5f)*8;
        }

        private float ShapeRiverTerrain(Vector2 p,float upland,float continental,float broad,float weather)
        {
            float z=p.y;
            float signedDistance=p.x-RiverCenter(z);
            float bend=RiverCenter(z-8)-2*RiverCenter(z)+RiverCenter(z+8);
            float outerSide=Mathf.Clamp(-bend*.64f,-1,1)*Mathf.Sign(signedDistance);
            float erosion=Noise(p.x,z,Seed+97,.091f);
            float halfWidth=4.7f+1.75f*Noise(0,z,Seed+917,.035f)+
                2.3f*(1-Mathf.SmoothStep(0,1,(continental-.16f)/.44f));
            float bankDistance=Mathf.Abs(signedDistance)-halfWidth-outerSide*.66f-(erosion-.5f)*1.6f;
            float pool=Noise(35,z,Seed+541,.053f);
            float bed=-1.55f-pool*1.10f;
            float slopeWidth=Mathf.Lerp(6.8f,3.6f,(outerSide+1)*.5f);
            float terrace=1.06f+broad*.65f+weather*.58f+(erosion-.5f)*.42f;
            float channel=Mathf.Lerp(bed,terrace,Mathf.SmoothStep(0,1,(bankDistance+3.8f)/slopeWidth));

            // A gravel ford rises to just below the water. It stays wet and blocks boats.
            float ford=FordWeight(p);
            if(channel<0&&ford>0)
                channel=Mathf.Lerp(channel,Mathf.Max(channel,-.18f-(erosion*.065f)),ford);

            float floodplain=35+weather*13;
            float valley=Mathf.Lerp(channel,upland,Mathf.SmoothStep(0,1,(bankDistance-5)/floodplain));
            float coast=Mathf.SmoothStep(0,1,(continental-.16f)/.46f);
            return Mathf.Lerp(Mathf.Min(upland,valley),valley,coast);
        }

        private float FordWeight(Vector2 p)
        {
            // Wide enough to form a continuous route on the navigation grid, with oblique approaches.
            float shift=Mathf.Clamp(p.x-RiverCenter(p.y),-12,12)*.24f;
            float crossing=Mathf.Min(Mathf.Abs(p.y+51+shift),Mathf.Abs(p.y-81-shift));
            return 1-Mathf.SmoothStep(0,1,(crossing-2.9f)/5.7f);
        }

        private Tile LandCover(Vector2 p,int cell,float height,float weather)
        {
            bool valley=Setup.Map==MapKind.RiverValley;
            float riverDistance=valley?Mathf.Abs(p.x-RiverCenter(p.y)):float.PositiveInfinity;
            float floodplain=1-Mathf.SmoothStep(0,1,(riverDistance-6)/22);
            float sediment=Noise(p.x,p.y,Seed+306,.067f);
            float moisture=Mathf.Clamp01(weather*.83f+floodplain*(.095f+weather*.12f));
            float woodland=Noise(p.x+(sediment-.5f)*15,p.y,Seed+79,.021f);
            float gaps=Noise(p.x,p.y,Seed+1224,.084f);
            float woodlandCover=Mathf.SmoothStep(0,1,(woodland+(gaps-.5f)*.25f-.44f)/.27f);
            float shore=valley&&riverDistance<17?.16f+sediment*.39f:.25f+sediment*.83f;
            Biome soil=height<=shore?Biome.Sand:height>=26.8f?Biome.Snow:
                height>13.5f?Biome.Gravel:woodlandCover>.54f?Biome.Forest:Biome.Meadow;
            float treeChance=.018f+woodlandCover*woodlandCover*.42f;
            treeChance+=floodplain*(.06f+.12f*gaps);
            bool tree=height>.84f&&height<21&&soil is (Biome.Forest or Biome.Meadow)&&
                LandscapeRandom(cell)<treeChance;
            return new Tile {
                Height=height,Soil=soil,Moisture=moisture,
                Fertility=Mathf.Clamp01(.43f+weather*.51f+floodplain*.08f-Mathf.Max(0,height-10)/29),
                Tree=tree,Ford=valley&&riverDistance<16&&height>=-.39f&&height<=.06f&&FordWeight(p)>.6f
            };
        }

        private float LandscapeRandom(int cell)
        {
            uint hash=unchecked((uint)cell*747796405u+(uint)Seed*2891336453u);
            hash=(hash^(hash>>16))*2246822519u;
            return ((hash^(hash>>13))&65535)/65535f;
        }
    }
}
