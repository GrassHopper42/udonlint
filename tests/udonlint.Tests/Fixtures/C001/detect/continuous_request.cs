using UdonSharp;
[UdonBehaviourSyncMode(BehaviourSyncMode.Continuous)]
public class ContinuousRequest : UdonSharpBehaviour
{
    public void Interact()
    {
        RequestSerialization(); // expect: C001 error
    }
}
