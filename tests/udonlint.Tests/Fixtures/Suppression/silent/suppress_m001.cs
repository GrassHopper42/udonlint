using UdonSharp;
public class SuppressMeta : UdonSharpBehaviour
{
    // udonlint: disable-next-line M001 -- 아래 사유 누락을 의도적으로 검토함
    // udonlint: disable-next-line C001
    [UdonSynced] public int score;
}
