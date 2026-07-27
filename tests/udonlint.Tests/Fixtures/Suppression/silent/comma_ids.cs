using UdonSharp;
public class CommaSuppression : UdonSharpBehaviour
{
    // udonlint: disable-next-line C001, P001 -- 두 규칙을 명시적으로 검토함
    [UdonSynced] public int score;
}
