using UdonSharp;
[UdonBehaviourSyncMode(BehaviourSyncMode.Continuous)]
public class ContinuousString : UdonSharpBehaviour
{
    [UdonSynced] public string title; // expect: C001 error
}
