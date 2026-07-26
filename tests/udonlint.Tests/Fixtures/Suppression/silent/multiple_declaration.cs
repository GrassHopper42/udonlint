using UdonSharp;
public class MultipleDeclaration : UdonSharpBehaviour
{
    // udonlint: disable-next-line C001 -- 같은 필드 선언의 모든 변수를 검토함
    [UdonSynced] public int left, right;
}
