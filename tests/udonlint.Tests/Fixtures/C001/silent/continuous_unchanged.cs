using UdonSharp;
[UdonBehaviourSyncMode(BehaviourSyncMode.Continuous)]
public class ContinuousUnchanged : UdonSharpBehaviour
{
    [UdonSynced] public int initialValue = 1;
}
