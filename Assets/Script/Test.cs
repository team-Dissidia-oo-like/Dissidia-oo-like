using System.Threading.Tasks;
using UnityEngine;

public class Test : MonoBehaviour
{
    TurnController turnController;
    void Start()
    {
        turnController = GetComponent<TurnController>();
    }

    // Update is called once per frame
    async Task Update()
    {
        if(Input.GetKeyDown(KeyCode.F))
        {
            while (true)
            {
                await turnController.Facilitator();
            }
        }
    }
}
