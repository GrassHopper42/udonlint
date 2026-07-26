using UdonSharp;
[UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
public class ManualArray : UdonSharpBehaviour
{
    [UdonSynced] public int[] values;
}
