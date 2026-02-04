using System.Collections.Generic;
using System.Linq;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UI;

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
    private List<(Charactor,int)> enemies = new List<(Charactor,int)>();
    private List<(Charactor,int)> members = new List<(Charactor,int)>();
    private List<(Charactor,int)> allCharactor = new List<(Charactor,int)>();
    void Start()
    {
        int i = 0;//ターンアイコンの数字、キャラクターの場所
        foreach(Charactor c in GameMaster.Instance.GetMember())
        //GameMasterのmembersは配列のままにしておきたいので、ここでリストに変換する
        {
            members.Add((c,i));
            i++;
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



        //[[[[[[[[[[[[以下、別の処理]]]]]]]]]]]]



        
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
        speedList.OrderBy(x => x.Item1.Item1.GetParameter().speed * x.Item2);//パラメータに乱数の倍率をかけて、昇順にソート
        speedList.Reverse();//反転させることで降順に変換

        List<(Charactor,int)> sortedSpeed = new List<(Charactor,int)>();
        foreach(var sl in speedList){sortedSpeed.Add(sl.Item1);}//乱数を取り除いた(Charactor,number)リストに変換 

        return sortedSpeed;
    }
    [SerializeField] Sprite[] playerTurn = new Sprite[3];
    [SerializeField] Sprite[] enemyTurn = new Sprite[3];
    [SerializeField] private Vector2 fstTurnIconPos;//後にPrivateにする
    [SerializeField] private float movePos;//横に動かす値 how much
    [SerializeField] GameObject baseObj;
    private Image image;
    private void UpdateTurnArray(List<(Charactor,int)> value)//ソートした順番にターンを回す
    {
        int i = 0;
        GameObject createObj;
        foreach(var charactor in value)
        {
            bool isEnemy = charactor.Item1.GetEnemy();
            Vector2 createPos = new Vector2(fstTurnIconPos.x + movePos*i  , 0);

            if (isEnemy)//敵だったら
            {
                createObj = Instantiate(baseObj , fstTurnIconPos , quaternion.identity);
                
                image = createObj.GetComponent<Image>();
                image.sprite = enemyTurn[i];

                //createObj.GetComponent<>().
            }

            i++;
        }
    }
}
