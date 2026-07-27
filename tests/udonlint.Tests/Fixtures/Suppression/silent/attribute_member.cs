using UdonSharp;
public class AttributeMember : UdonSharpBehaviour
{
    // udonlint: disable-next-line C001 -- 속성 포함 멤버 전체를 억제함
    [UdonSynced]
    public int score;
}
