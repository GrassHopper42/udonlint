// udonlint: disable-next-line C001 -- 시도
public class ClassLevelDirective // expect: M002 warning
{
    [UdonSynced] public int score; // expect: C001 warning
}
