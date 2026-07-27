using UdonSharp;
[UdonBehaviourSyncMode(BehaviourSyncMode.NoVariableSync)]
public class NoVariableSynced : UdonSharpBehaviour
{
    [UdonSynced] public float progress; // expect: C001 error
}
