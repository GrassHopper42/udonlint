using UdonSharp;
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class NoneSynced : UdonSharpBehaviour
{
    [UdonSynced] public int score; // expect: C001 error
}
