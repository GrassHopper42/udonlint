using UdonSharp;
public class SerializationOwner : UdonSharpBehaviour
{
}

[UdonBehaviourSyncMode(BehaviourSyncMode.Continuous)]
public class ExternalRequest : UdonSharpBehaviour
{
    private SerializationOwner other;
    public void Interact()
    {
        other.RequestSerialization();
    }
}
