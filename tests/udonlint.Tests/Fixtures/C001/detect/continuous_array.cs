using UdonSharp;
[UdonBehaviourSyncMode(BehaviourSyncMode.Continuous)]
public class ContinuousArray : UdonSharpBehaviour
{
    [UdonSynced] public int[] values; // expect: C001 error
}
