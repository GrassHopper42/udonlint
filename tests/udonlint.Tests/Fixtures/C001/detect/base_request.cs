using UdonSharp;
[UdonBehaviourSyncMode(BehaviourSyncMode.Continuous)]
public class BaseRequest : UdonSharpBehaviour
{
    public void Interact()
    {
        base.RequestSerialization(); // expect: C001 error
    }
}
