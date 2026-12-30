using UnityEngine;
using PickleballGame.Core;

namespace PickleballGame.Gameplay
{
    internal sealed partial class CourtMotion
    {
        // Visual intent only. Shot selection and ball flight stay with the controllers.
        enum Form { Drive, Return, Serve, Topspin, Slice, Lob, Drop, Dink, Block, Reset, Volley, SpeedUp, Smash, Erne, ATP }

        static Form Resolve(ShotType shot, Technique style, bool volley, bool smash, bool returning)
        {
            if(smash) return Form.Smash;
            if(shot==ShotType.Serve) return Form.Serve;
            return style switch
            {
                Technique.Topspin=>Form.Topspin, Technique.Block=>Form.Block,
                Technique.Reset=>Form.Reset, Technique.ThirdDrop=>Form.Drop,
                Technique.SpeedUp=>Form.SpeedUp, Technique.Erne=>Form.Erne,
                Technique.ATP=>Form.ATP,
                _=>shot switch
                {
                    ShotType.Dink=>Form.Dink, ShotType.Slice=>Form.Slice, ShotType.Lob=>Form.Lob,
                    _=>returning ? Form.Return : volley ? Form.Volley : Form.Drive
                }
            };
        }

        // Seconds spent preparing, swinging into contact, and following through.
        // Total starts at contact and includes the return to the ready position.
        readonly struct Timing
        {
            public readonly float prepare,entry,exit,total;
            public Timing(float prepare,float entry,float exit,float total)
            {
                this.prepare=prepare; this.entry=entry; this.exit=exit; this.total=total;
            }

            public static Timing For(Form kind)=>kind switch
            {
                Form.Serve   =>new(.46f,.18f,.253f,.56f),
                Form.Return  =>new(.41f,.147f,.194f,.46f),
                Form.Topspin =>new(.52f,.19f,.225f,.55f),
                Form.Slice   =>new(.48f,.18f,.208f,.49f),
                Form.Lob     =>new(.48f,.216f,.265f,.575f),
                Form.Drop    =>new(.45f,.192f,.218f,.48f),
                Form.Dink    =>new(.405f,.148f,.161f,.397f),
                Form.Block   =>new(.298f,.094f,.094f,.254f),
                Form.Reset   =>new(.39f,.152f,.168f,.388f),
                Form.Volley  =>new(.305f,.103f,.116f,.274f),
                Form.SpeedUp =>new(.32f,.102f,.123f,.308f),
                Form.Smash   =>new(.55f,.166f,.218f,.55f),
                Form.Erne    =>new(.38f,.135f,.162f,.397f),
                Form.ATP     =>new(.46f,.174f,.213f,.495f),
                _            =>new(.52f,.175f,.2376f,.54f)
            };
        }

        // All points are blade centres in metres in player space. A single
        // velocity vector at impact joins the two cubics, even on a soft catch.
        readonly struct SwingPath
        {
            public readonly Vector3 set, finish, velocity, loop;
            public readonly float coil, unwind, open, roll, finishRoll, setRoll;

            SwingPath(Vector3 set,Vector3 finish,Vector3 velocity,float coil,float unwind,
                float open,float setRoll,float roll,float finishRoll,Vector3 loop=default)
            {
                this.set=set; this.finish=finish; this.velocity=velocity;
                this.coil=coil; this.unwind=unwind; this.open=open;
                this.setRoll=setRoll; this.roll=roll; this.finishRoll=finishRoll; this.loop=loop;
            }

            public static SwingPath Select(Form kind,float s,Vector3 hit)
            {
                float h=Mathf.Clamp(hit.y,.35f,1.48f);
                float angle=s*Mathf.Lerp(151,57,Mathf.InverseLerp(.32f,1.35f,Mathf.Max(.46f,h)));
                Vector3 At(float x,float y,float z)=>new Vector3(s*x,Mathf.Max(.17f,h+y),z);
                Vector3 Push(float x,float y,float z)=>new Vector3(hit.x-s*x,
                    Mathf.Clamp(hit.y+y,.17f,1.72f),Mathf.Clamp(hit.z+z,.28f,.815f));
                Vector3 Across(float x,float y,float z)=>new Vector3(-s*x,y,z);
                switch(kind)
                {
                    // Absorb the incoming pace at chest height. The reset gives
                    // more at the knees, opens under the ball, then carries it up.
                    case Form.Block:
                        return new(Push(.012f,.025f,.044f),Push(.096f,-.066f,-.146f),
                            Across(.21f,-.32f,-1.1f),5,3,.085f,36*s,angle*.68f,s*32);
                    case Form.Reset:
                        return new(Push(.08f,.095f,-.075f),Push(.175f,.205f,-.028f),
                            Across(.48f,-.72f,-1.28f),12,8,.39f,74*s,angle,s*89);
                    case Form.Volley:
                        return new(At(.315f,.115f,.375f),Push(.065f,-.033f,.218f),
                            Across(.58f,-.64f,3.75f),17,14,.045f,32*s,angle*.76f,54*s);
                    case Form.SpeedUp:
                        return new(At(.38f,-.255f,.34f),Push(.62f,.248f,.082f),
                            Across(3.9f,3.05f,3.45f),23,28,-.165f,119*s,angle,-41*s);
                    case Form.Dink:
                        return new(At(.35f,-.095f,.39f),Push(.018f,.208f,.144f),
                            Across(.15f,1.22f,1.55f),11,6,.335f,121*s,angle,99*s);
                    case Form.Drop:
                        return new(At(.5f,-.178f,.17f),Push(.19f,.435f,.235f),
                            Across(1.13f,2.12f,2.78f),28,17,.235f,119*s,angle,58*s);
                    case Form.Return:
                        return new(At(.51f,.085f,.22f),new(-s*.135f,Mathf.Clamp(h+.47f,.91f,1.38f),.67f),
                            Across(2.2f,2.48f,4.36f),34,26,.105f,73*s,angle,17*s,new(0,-.14f,0));
                    case Form.Serve:
                        return new(new(.665f,.71f,-.165f),new(-.305f,1.565f,.405f),
                            new(-2.05f,3.4f,5.25f),44,43,.09f,112,115,-31,new(.06f,-.21f,.075f));
                    case Form.Slice:
                        return new(At(.53f,.445f,.165f),Push(-.044f,-.318f,.228f),
                            Across(.53f,-3.26f,3.69f),38,19,.43f,29*s,angle*.92f,117*s);
                    case Form.Lob:
                        return new(At(.42f,-.187f,.225f),new(.22f*s,1.795f,.525f),
                            Across(.58f,4.39f,2.71f),24,15,.62f,138*s,angle,12*s);
                    case Form.Topspin:
                        return new(At(.63f,-.14f,s>0?.028f:.198f),new(-s*.418f,1.67f,.445f),
                            Across(3.49f,5.32f,4.03f),51,53,-.225f,92*s,angle+12*s,-79*s,
                            new(.052f*s,Mathf.Max(.155f,h-.48f)-Mathf.Max(.17f,h-.14f),.06f));
                    // The overhead is right-handed on both halves of the court.
                    case Form.Smash:
                        return new(new(.42f,1.77f,-.115f),new(-.34f,.755f,.54f),
                            new(-2.4f,-4.05f,5.06f),46,47,-.355f,47,9,-108,new(.12f,.28f,0));
                    case Form.Erne:
                        return new(At(.4f,.295f,.255f),Push(.38f,-.33f,.16f),
                            Across(3.05f,-2.98f,4.68f),31,34,-.26f,37*s,angle*.78f,112*s);
                    case Form.ATP:
                        return new(At(.61f,.015f,.04f),Push(.415f,.078f,.235f),
                            Across(2.94f,.76f,5.08f),42,33,.05f,118*s,angle,93*s);
                    default:
                        return s>0
                            ? new(new(.69f,Mathf.Clamp(h+.17f,.78f,1.31f),-.085f),new(-.39f,1.46f,.37f),
                                default,55,49,-.075f,64,angle,-41)
                            : new(new(-.63f,Mathf.Clamp(h+.17f,.78f,1.33f),.25f),new(.53f,1.43f,.42f),
                                default,62,39,-.06f,-64,angle,35);
                }
            }

            public Vector3 Arc(Timing timing,Vector3 hit,float forward,float through,bool following)
            {
                if(following)
                    return Cubic(hit,hit+velocity*(timing.exit/3),finish,finish,through);
                float u=forward*forward*(1.5f-.5f*forward);
                var approach=hit-velocity*(timing.entry/4.5f);
                approach.y=Mathf.Max(.115f,approach.y);
                return Cubic(set,set+loop,approach,hit,u);
            }
        }
        // Weight transfer relative to the normal ready stance. Positive reach
        // is toward the hitting side. A block yields, a punch goes forward.
        readonly struct Transfer
        {
            public readonly float lateral, rise, advance, pitch, bank, stagger, push;
            Transfer(float lateral,float rise,float advance,float pitch,float bank,float stagger,float push)
            {
                this.lateral=lateral; this.rise=rise; this.advance=advance;
                this.pitch=pitch; this.bank=bank; this.stagger=stagger; this.push=push;
            }

            public static Transfer For(Form kind,float load,float hit,float finish,float active,float low,float landing)
            {
                float stay=hit+finish;
                return kind switch
                {
                    Form.Dink    =>new(.016f*hit,-.026f*active,.036f*stay,4*stay,0,.48f,0),
                    Form.Block   =>new(0,-.02f*finish,-.115f*finish,2*load-4*finish,0,.21f,0),
                    Form.Reset   =>new(0,-.099f*stay,-.087f*finish,9*stay,0,.32f,0),
                    Form.Volley  =>new(.02f*load,.008f*finish,.091f*finish,8*stay,0,.64f,.3f),
                    Form.SpeedUp =>new(.018f*load,-.061f*load+.036f*finish,.04f*stay,6*load,0,.7f,.52f),
                    Form.Serve   =>new(.052f*load-.037f*finish,-.04f*load,.105f*finish-.024f*load,6*load,-5*load,1.18f,1),
                    Form.Return  =>new(.035f*load,-.054f*load,.079f*finish,6*load,0,.87f,.56f),
                    Form.Topspin =>new(.037f*load,-.084f*load+.059f*finish,.022f*hit,6*load,5*finish,1,1),
                    Form.Slice   =>new(.031f*hit,-.065f*finish,.07f*stay,9*finish,0,.96f,.54f),
                    Form.Lob     =>new(0,-.055f*load+.046f*finish,0,-13*finish,0,.64f,.75f),
                    Form.Drop    =>new(0,-.03f*load,.051f*stay,3*hit,0,.83f,.48f),
                    Form.Smash   =>new(-.03f*load,-.069f*load-.072f*landing,.059f*finish,-12*load+18*finish,7*load,.96f,.44f),
                    Form.Erne    =>new(.073f*hit,-.054f*finish,.071f*stay,9*finish,-9*hit,.78f,.62f),
                    Form.ATP     =>new(.09f*hit,-(.053f+.033f*low)*stay,.042f*hit,8*hit,-10*hit,1.02f,.52f),
                    _            =>new(0,0,0,0,0,1,1)
                };
            }
        }

        static Vector3 FreeHand(Form kind,Vector3 normal,float side,float coil,float impact,float unwind)
        {
            Vector3 Out(float x,float y,float z)=>new Vector3(-x,y,z);
            switch(kind)
            {
                case Form.Block: return Out(.166f,1.113f,.426f);
                case Form.Reset: return Out(.284f,.915f,.397f);
                case Form.Dink: return Out(.335f,.913f,.349f);
                case Form.SpeedUp: return Out(.286f,1.134f,.305f);
                case Form.Volley: return Out(.344f,1.08f,.263f);
                case Form.Drop: return Out(.403f,.97f,.425f);
                case Form.Lob: return Out(.396f,1.015f+.217f*unwind,.391f);
                case Form.Slice: return Out(.26f+.265f*unwind,1.065f+.103f*coil,.365f-.25f*unwind);
                case Form.Smash: return Vector3.Lerp(Out(.31f,.87f,.328f),Out(.16f,1.62f,.486f),coil);
                case Form.ATP: return Out(.42f,.934f,.22f-.163f*impact);
                case Form.Erne: return Out(.455f,1.117f,.242f-.155f*impact);
                case Form.Serve: return Out(.376f,1.032f,.31f);
                case Form.Return: return Out(.365f,.985f,.369f);
                case Form.Topspin: return side>0 ? Vector3.Lerp(Out(.34f,.99f,.235f),Out(.044f,1.152f,.566f),coil) : normal;
                default: return normal;
            }
        }
    }
}
