[UdonBehaviourSyncMode(BehaviourSyncMode.Continuous)]
public class LambdaBlockNotSuppressed
{
    public void Start()
    {
        // udonlint: disable-next-line C001 -- 람다 블록으로 블록 억제 시도
        System.Action a = () =>
        {
            RequestSerialization(); // expect: C001 error
        };
    }
}
