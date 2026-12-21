using System.Linq;
using UnityEditor;
using UnityEngine;

// 캐릭터 관리 창: 대원 설정 기록(이름을 누르면 뜨는 글)과 고유 카드 4장(전투 스킬 설명)을 넣는다.
// Tools > Main Menu > Install Character Profiles
public static class CharacterProfileInstaller
{
    const string Folder = "Assets/GameFolder/Data/Characters/";

    [MenuItem("Tools/Main Menu/Install Character Profiles")]
    public static void Install()
    {
        var battle = AssetDatabase.LoadAssetAtPath<BattleSystem.BattleSettings>("Assets/Battle/Data/BattleSettings.asset");
        int filled = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:CharacterData", new[] { Folder }))
        {
            var data = AssetDatabase.LoadAssetAtPath<CharacterData>(AssetDatabase.GUIDToAssetPath(guid));
            if (data == null) continue;
            switch (data.displayName)
            {
                case "연지화":
                    data.code = "s10-19-41"; data.role = "실험체 · SAFE 등급"; data.defense = 5;
                    data.description = "붉은 피의 고리가 머리 위를 떠다니는 식물 계열 실험체. 재생력을 높여 주는 이능을 지녔다.";
                    data.profile = Yeon; break;
                case "차이설":
                    data.role = "대한민국 특수 2부대 대장"; data.defense = 5;
                    data.description = "그림자 계열 능력의 달인. 전투 밖에선 까칠하지만 전투에서는 누구보다 진지하다.";
                    data.profile = Chai; break;
                case "토드":
                    data.code = "n09-26-13"; data.role = "실험체 · 방어형"; data.defense = 20;
                    data.description = "거북이의 방어 능력을 지닌 친화적인 실험체. 경상도 사투리를 쓰고 도발에 능하다.";
                    data.profile = Todd; break;
                case "티메르":
                    data.code = "d01-04-18"; data.role = "실험체 · DANGEROUS 등급"; data.defense = 5;
                    data.description = "시간을 다스리는 능력을 위해 만들어진 실험체. 현재 능력이 봉인되어 있다.";
                    data.profile = Timer; break;
                default: continue;
            }
            // 고유 카드 4장 = 전투 스킬 1~3 + 궁극기 (이름으로 전투 캐릭터를 찾는다)
            var fighter = battle != null && battle.availableParty != null ? battle.availableParty.FirstOrDefault(c => c != null && c.displayName == data.displayName) : null;
            if (fighter != null)
            {
                data.maxHp = fighter.maxHealth; // 관리 창 체력 = 전투 체력
                var skills = new[] { fighter.skill1, fighter.skill2, fighter.skill3, fighter.ultimateSkill };
                data.uniqueCards = new CharacterData.UniqueCard[CharacterData.UniqueCardCount];
                for (int i = 0; i < skills.Length; i++)
                {
                    var s = skills[i];
                    if (s == null) { data.uniqueCards[i] = new CharacterData.UniqueCard(); continue; }
                    var lines = s.GetTooltipText().Split('\n').Skip(1).Select(l => l.Trim()).Where(l => l.Length > 0); // 첫 줄(이름)은 제목으로
                    data.uniqueCards[i] = new CharacterData.UniqueCard
                    {
                        cardName = s.displayName,
                        description = string.Join("\n", lines),
                        art = s.cardSprite != null ? s.cardSprite : fighter.battleSprite,
                    };
                }
            }
            EditorUtility.SetDirty(data);
            filled++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log("CHARACTER_PROFILES_INSTALLED " + filled);
    }

    const string Yeon =
@"<color=#9fc3ff>개체 별칭</color>  연지화
<color=#9fc3ff>코드</color>  s10-19-41  (등급 S[safe] · 10월 19일 · 41번째 실험체)
<color=#9fc3ff>생일</color>  9월 16일
<color=#9fc3ff>키 / 몸무게</color>  146cm / 42kg
<color=#9fc3ff>외형</color>  10~13세의 여자아이처럼 보인다. (실제로는 무성에 가깝다.)

<color=#9fc3ff>특징</color>
붉은 피의 고리가 머리 위를 둥둥 떠다닌다. 아카샤의 영향을 받은 실험체 중 특이하게도 호의적이며, 재생력을 높여 주는 특이한 이능을 가지고 있다. 지식 수준이 굉장히 높아 연구원들과 비교해도 뒤지지 않는다. 자신을 탄생시킨 연구원의 말을 잘 따른다. 왼쪽 얼굴에 빈카(vinca)가 피어 있다.

<color=#9fc3ff>기록</color>
Project Error 실험실 B5층 식물 계열 연구실에서 진행하던 '식물에게 아카샤를 주입하면 어떤 반응이 일어나는가' 실험의 결과, [인간과 유사한 모습을 가지려 함]이 관찰되었다. 이를 계기로 〔　〕 연구원이 진행한 ""아카샤를 주입한 인간과 유사한 식물 탄생"" 실험 도중, 41번째 개체인 빈카(vinca)에서 나타난 실험체이다.

발견 당시부터 말이 가능했으며 〔　〕 연구원에게는 특히 우호적이었다. 지식 수준이 높고 탈출하려는 의도가 없어, 상층부의 허락하에 B5층 일부 구역(일반 구역)을 마음대로 다닐 수 있게 해 두었다. 지식 수준이 높다는 것이 밝혀진 뒤에는 실험 구역 또한 개방하여 연구 조수로 활동할 수 있게 하였다.

음식이나 물, 햇빛 대신 피로 영양분을 섭취하며, 피의 종류는 상관없는 듯하다.";

    const string Chai =
@"<color=#9fc3ff>이름</color>  차이설
<color=#9fc3ff>소속</color>  대한민국 특수 2부대 대장
<color=#9fc3ff>생일</color>  7월 7일
<color=#9fc3ff>키 / 몸무게</color>  172cm / 54kg

<color=#9fc3ff>특징</color>
그림자 계열 특수 능력을 다루는 능력이 뛰어나다. 그림자를 무기나 이동기로 활용하며, 다수를 상대할 때 두각을 보인다.

성격은 까칠한 편으로 전투 환경 밖에서는 비협조적인 모습을 보이지만, 전투에서는 그 누구보다 진지하게 임한다. 그림자를 다루는 훈련으로 그림자 인형을 만들어 움직이곤 한다.

<color=#9fc3ff>기록</color>
왕가의 명령을 받아 실험실에 침입하던 중 사건에 휘말려 합류하게 되었다.";

    const string Todd =
@"<color=#9fc3ff>이름</color>  토드
<color=#9fc3ff>코드</color>  n09-26-13
<color=#9fc3ff>생일</color>  5월 23일
<color=#9fc3ff>키 / 몸무게</color>  179cm / 76kg

<color=#9fc3ff>특징</color>
방어 능력의 영향을 받아서인지 친화적인 성격을 가지고 있다. 연구원들의 보고서 내용에 따르면 곧 safe 등급으로 하향될 예정이었던 것 같다.

생긴 것과 다르게 경상도 사투리를 사용한다. 거북이의 능력을 가진 이유는 바다에서 살았기 때문인 것 같다.

보기와 다르게 도발을 꽤나 잘하는 편이다. 소문으로는 부모님을 잘 건드는 것 같다.";

    const string Timer =
@"<color=#9fc3ff>이름</color>  티메르
<color=#9fc3ff>코드</color>  d01-04-18
<color=#9fc3ff>생일</color>  12월 30일
<color=#9fc3ff>키 / 몸무게</color>  206cm / 102kg

<color=#9fc3ff>특징</color>
생긴 것과 다르게 말을 잘하며, 말하는 것을 보아 시골에서 자란 듯하다.

등급이 dangerous인 이유는 능력 때문이며, 현재는 능력이 봉인된 상태이다. 능력이 해제되면 대도시 3개 정도 크기 안에 있는 사람들을 모두 죽일 정도로 강력한 능력을 가지고 있다.

<color=#9fc3ff>기록</color>
처음 만들어질 때 아카식 레코드의 시간을 다스리는 능력을 다루기 위해 실험되었다. 연구원에게는 악감정도, 좋은 감정도 가지고 있지 않다.";
}
