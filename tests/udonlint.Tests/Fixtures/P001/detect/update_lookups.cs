public class UpdateLookups
{
    public void Update()
    {
        var renderer = GetComponent<Renderer>(); // expect: P001 warning
        var target = GameObject.Find("Target"); // expect: P001 warning
        var player = VRCPlayerApi.GetPlayerById(1); // expect: P001 warning
    }
}
