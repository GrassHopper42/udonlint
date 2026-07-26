using UdonSharp;
public class MissingReason : UdonSharpBehaviour
{
    // udonlint: disable-next-line C001
    [UdonSynced] public int score; // expect: M001 warning
}
