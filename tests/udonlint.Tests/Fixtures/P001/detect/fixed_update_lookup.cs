public class FixedUpdateLookup
{
    public void FixedUpdate()
    {
        var target = GameObject.Find("Target"); // expect: P001 warning
    }
}
