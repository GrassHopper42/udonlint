using UdonSharp;
[UdonBehaviourSyncMode(BehaviourSyncMode.Continuous)]
public class LoopWrite : UdonSharpBehaviour
{
    [UdonSynced] public int total;
    public void Recalculate()
    {
        for (var index = 0; index < 10; index++)
        {
            total = total + index;
        }
    }
}
