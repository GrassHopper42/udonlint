using UdonSharp;
public class ImplicitMode : UdonSharpBehaviour
{
    [UdonSynced] public int score; // expect: C001 warning
}
