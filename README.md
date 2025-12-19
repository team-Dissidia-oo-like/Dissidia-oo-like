# Dissidia-oo-like
細かい設計は「DesignSheet.md」に記載してるよ！

# 旧カーソルシステム
```mermaid
classDiagram

class Submit{
    # void Select()
}
class MenuAbstract{
    - Image image
    + Sprit onImage
    + Sprit offImage
    - void Start()
    + void OnImage()
    + void OffImage()
    # void Select()
}

class CursorArow{
    - bool isUp
    - bool isDown
    - bool isLeft
    - bool isRight
    - GameObject startCursor
    - RectTransform cursorRect
    - CursorMaster cursorMaster
    - float radius
    - float margin
    - bool isHoldUp
    - bool isHoldDown
    - bool isOver
    + GameObject cursorObject
    + int cursorIndex
    + List &lt MenuAbstract &gt menuArray
    - void Start()
    - void switchingMethod(string key)
    - void Update()
    - void OnFire()
    - void getHold()
    - void homeCursor()
    - void charactorCursor(int len_of_row)
    - void enemyInfoCursor()
    + void OnMove()
    + void UpdateCursor(GameObject newCursorObj)
    + void UpdateMenu()
    + void set_Radius_and_Margin(float r , float m , bool over)
}
class CursorMaster{
    - MenuDataList menuDataList
    - CursorArow cursorArow
    + string moveKey
    - void Start()
    + void changeKey()
}

class CharactorIcon{
    - string myName
    - GameObject gm
    - CursorMater cursorMaster
    - CursorArow cursorArow
    + GameObject nextCursor
    + bool isDummy
    - void Start()
    # Void Select() 
}
class Icon{
    - GameObject nextCursor
    - GameObject gameMaster
    - CursorMaster cursorMaster
    - CursorArow cursorArow
    - MemberSetting membersetting
    + int myIndex
    + string selectedCharacterName
    - void Start()
    - void Update()
    # void Select()
}

class E_Icon{
    + string enemyName
    + GameObject enemyInfoObj
    - GameObject gm
    - CursorArow cursorArow
    - CursorMaster cursorMaster
    - void Start()
    # void Select()
}
class MemberSetting{
    - int memberIndex
    + GameObject iconObj
    + string[] nemeArray
    + void setIndex(int nowIndex,GameObject nowObj)
    + void setCharactor(string selectName)
}
class MenuDataList{
    - GameObject[] homeObj
    - GameObject[] charactorListObj
    + Dictionary &lt string,GameObject[] &gt menuStrage
    - void Awake()
    + void addMenu(string keyName , GameObject[] menu)
    + void updateCharactorMenu(string keyName)
}
class enemyInfomation{
    - float margin
    - RectTransform rectTransform
    - CursorArow cursorArow
    - GameObject gm
    - bool isOver
    - void Awake()
    - void Start() 画面から見切れるか否かを判定
    # void Select() null
}


MenuAbstract --> CharactorIcon
MenuAbstract --> Icon
MenuAbstract --> Submit
MenuAbstract --> E_Icon

Icon ..|> CursorMaster :changeKey("charactorList")
Icon ..|> CursorArow :UpdateCursor(nextCursor)
Icon ..|> CursorArow :cursorIndex = 0
Icon ..|> CursorArow :UpdateMenu()
Icon ..|> MemberSetting :setIndex(myIndex,gameObject)

CursorMaster *-- CursorArow :参照（moveKey)

CharactorIcon ..|> CursorArow :UpdateCursor(nextCursor)
CharactorIcon ..|> MemberSetting :setCharacter(myName)
CharactorIcon --o MemberSetting :select()
MemberSetting --o Icon :CharactorIcon.select()
Icon --o CharactorIcon :return(myIndex)
CharactorIcon ..|> CursorArow :cursorIndex = myIndex
CharactorIcon ..|> CursorMaster :chageKey("home")

CursorMaster -- MenuDataList
MenuDataList --|> MemberSetting :nameArrayを取得
MenuDataList --|> CharactorIcon :isDummyを判定

CursorArow ..|> MenuAbstract : do-select()

enemyInfomation --> CursorArow : UpdateCursor(gameObject)
enemyInfomation --> CursorArow : set_Radius_and_Margin(rectTransform.sizeDelta.y/2 , margin , isOver)

E_Icon ..|> CursorArow : UpdateCursor(enemyInfoObj)
E_Icon ..|> CursorArow : UpdateMenu()
E_Icon ..|> CursorArow : cursorIndex = 0
E_Icon ..|> CursorMaster : changeKey("enemyInformation")


```