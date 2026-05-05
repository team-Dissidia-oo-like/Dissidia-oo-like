using System.Collections.Generic;
using System.Linq;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;
using System.Threading.Tasks;
using TMPro;
using TMPro.EditorUtilities;
using Unity.VisualScripting;
using JetBrains.Annotations;
using System;

public class TurnMnager : MonoBehaviour
{
    public static TurnMnager Instance {get; private set;}
    private void Awake()//singleton処理
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }



    [SerializeField] List<Charactor> rowEnemies = new List<Charactor>();//インスペクターからインプット
        public List<Charactor> GetEnemies() => rowEnemies;
    private List<(Charactor,int)> enemies = new List<(Charactor,int)>();
    private List<(Charactor,int)> members = new List<(Charactor,int)>();
    private List<(Charactor,int)> allCharactor = new List<(Charactor,int)>();
    [SerializeField] Charactor[] charactors;public Charactor[] GetCharactors() => charactors;
    void Start()
    {
        int i = 0;//ターンアイコンの数字、キャラクターの場所

        try
        {
            foreach(Charactor c in GameMaster.Instance.GetMember())
            //GameMasterのmembersは配列のままにしておきたいので、ここでリストに変換する
            {
                if(c != null)members.Add((c,i));
                i++;
            }
        }
        catch
        {
            foreach(Charactor c in charactors)
            //GameMasterのmembersは配列のままにしておきたいので、ここでリストに変換する
            {
                if(c != null)members.Add((c,i));
                i++;
            }
        }
        
        i = 0;//初期化
        foreach(Charactor c in rowEnemies)
        //Enemiesを(charactor,int)にする処理
        {
            enemies.Add((c,i));
            i++;
        }

        //charactorとenemiesを一つのリストにまとめる
        allCharactor.AddRange(members);
        allCharactor.AddRange(enemies);
        
    }



    [SerializeField]float ranMin = 0.8f;
    [SerializeField]float ranMax = 1.2f;
    private List<(Charactor,int)> TurnJudge()//[パラメータ + 乱数]で行動順を決める
    {
        
        List<((Charactor,int),float)> speedList = new List<((Charactor,int),float)>();
        foreach((Charactor,int) chara in allCharactor)
        {
            float ran = UnityEngine.Random.Range(ranMin,ranMax);
            speedList.Add((chara,ran));
        }
        speedList = speedList.OrderBy(x => x.Item1.Item1.GetParameter().speed * x.Item2).Reverse().ToList();//パラメータに乱数の倍率をかけて、昇順にソート

        List<(Charactor,int)> sortedSpeed = new List<(Charactor,int)>();
        int i = 0;
        foreach(var sl in speedList){sortedSpeed.Add(sl.Item1);Debug.Log(i+"|"+sl.Item1.Item1.GetParameter().speed);i++;}//乱数を取り除いた(Charactor,number)リストに変換 

        return sortedSpeed;
    }


    [SerializeField] GameObject panel;//ターン開始時に出てくるメッセージパネル
    [SerializeField] float p_moveDistance;
    private async Awaitable Anim_StartTurn(int n)
    {
        panel.transform.GetChild(1).GetComponent<TextMeshProUGUI>().text = $"Turn{n}";

        panel.GetComponent<RectTransform>().DOAnchorPosY(p_moveDistance,moveSpeed);//下に移動

        await Awaitable.WaitForSecondsAsync(2);//2秒待つ

        panel.GetComponent<RectTransform>().DOAnchorPosY(p_moveDistance*2,moveSpeed);//元の位置に移動

        await Awaitable.WaitForSecondsAsync(1);

    }



    [SerializeField] Sprite[] playerTurn = new Sprite[3];
    [SerializeField] Sprite[] enemyTurn = new Sprite[3];
    [SerializeField] private Vector2 fstTurnIconPos;//後にPrivateにする
    private float movePos = 45f;//fstTurnIconに加算させる値
    [SerializeField]float moveDistance = 200f , waitSecond , moveSpeed;//アニメーションで移動する距離 
    [SerializeField] GameObject baseObj , canvas0;
    private async Awaitable Anim_LineUpTurnIcon(List<(Charactor,int)> value)//ソートした順番にターンIconを配置する演出
    {
        int i = 0;
        GameObject createdObj;

        foreach(var charactor in value)//ターンアイコンが並ぶアニメーション
        {
            bool isEnemy = charactor.Item1.GetEnemy();//そのキャラクターが敵か否かを取得する(敵だったらtrue)
            Vector2 createPos = new Vector2(fstTurnIconPos.x + movePos*i  , 0);//オブジェクトを出現させる座標を取得

            createdObj = Instantiate(baseObj,canvas0.transform);//Canvas0の子としてBaseObjを生成
            RectTransform rectTransform = createdObj.GetComponent<RectTransform>();
            rectTransform.anchoredPosition = createPos;//初期座標へ移動させる

            if (isEnemy)createdObj.GetComponent<Image>().sprite = enemyTurn[charactor.Item2];
            else createdObj.GetComponent<Image>().sprite = playerTurn[charactor.Item2];
            //敵OR味方のTurnIconをSpriteに設定

            rectTransform.DOAnchorPos(new Vector2(createPos.x - moveDistance , 0),moveSpeed);//Vector2(createPos.x - moveDistance , 0)に0.2sで移動
            i++;

            await Awaitable.WaitForSecondsAsync(waitSecond);//0.3s待つ
        }
    }


    private List<(Charactor,int)> waitingMems = new List<(Charactor,int)>();
    public async Task test()
    {
        waitingMems = TurnJudge();

        await Anim_StartTurn(1);
        await Anim_LineUpTurnIcon(waitingMems);

        int i = 0;
        
        while (true)
        {

            await CreateAbilityList.Instance.CreateAL(waitingMems[i].Item1);

            try//テストプレイ用にtryをかませている
            {
            GameMaster.Instance.SetMemInd(i);//今、選択中のキャラクターのIndexをGameMasterに渡す
            }
            catch
            {
                
            }

            i++;

            await Controller.Instance.FeatureTurn();

            if(waitingMems.Count() == 0)break;
        }
    }

}
