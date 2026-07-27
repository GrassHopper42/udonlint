[UdonBehaviourSyncMode(BehaviourSyncMode.Continuous)]
public class LambdaExpressionSuppressed
{
    public void Start()
    {
        // udonlint: disable-next-line C001 -- 식 본문 한 줄은 정당한 next-line 대상
        System.Action a = () => RequestSerialization();
    }
}
