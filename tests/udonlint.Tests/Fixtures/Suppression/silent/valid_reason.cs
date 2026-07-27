using UdonSharp;
public class ValidSuppression : UdonSharpBehaviour
{
    // udonlint: disable-next-line C001 -- 인스펙터 모드는 외부 배포 규약으로 고정됨
    [UdonSynced] public int score;
}
