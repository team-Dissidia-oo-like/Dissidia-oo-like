using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

public class Submit : MenuAbstract
{
    MemberSetting memberSetting;
    DontDestroy dontDestroy;
    Camera renderCamera;
    GameObject gm , dd;
    [SerializeField] private RenderTexture renderTexture;
    void Start()
    {
        gm = GameObject.Find("GameMaster");
        dd = GameObject.Find("DontDestroy");
        dontDestroy = dd.GetComponent<DontDestroy>();

        renderCamera = Camera.main.transform.GetChild(0).GetComponent<Camera>(); 
    }
    public override void Select()
    {
        memberSetting = gm.GetComponent<MemberSetting>();
        if(isStart_f(memberSetting.nameArray))
        {
            StartCoroutine(battleStart());
        }

        else Debug.Log("all charactor null!");
    }
    IEnumerator battleStart()
    {
        Debug.Log("mission Start!");
            for(int i = 0; i < memberSetting.nameArray.Length; i++)
            {
                dontDestroy.member[i] = memberSetting.nameArray[i];   
            }

            renderCamera.enabled = true;
            renderCamera.targetTexture = renderTexture;                                 // 投影、開始
            yield return null;                                                          // 1f待ってもらって映像をレンダーテクスチャに投影する
            renderCamera.targetTexture = null;
            renderCamera.enabled = false; 

            //yield return new WaitForEndOfFrame();


            /*
            Texture2D screenTexture = ScreenCapture.CaptureScreenshotAsTexture();
            Sprite newSprite = Sprite.Create(
            screenTexture,
            new Rect(0, 0, screenTexture.width, screenTexture.height),
            new Vector2(0.5f, 0.5f)
            );

            dontDestroy.sprite = newSprite;
            */
        SceneManager.LoadScene("mission1-battle");
    }
    bool isStart_f(string[] members)
    {
        bool ans = true;
        int num = 0;
        foreach(string name in members)
        {
            if(name == "")num++;
        }
        if(num == members.Length)ans = false;

        return ans;
    }
    private void CaptureScreenShot(string filePath)
    {
        ScreenCapture.CaptureScreenshot(filePath);
    }
}
