using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

// ===== 防篡改校验。启动时比对发布目录里每个源码文件的 SHA-256，被改过就退出游戏。 =====

namespace AotWings
{

    internal static class Integrity
    {

        private const string Manifest = @"
ActorMotion.cs	d37688e9137d3a71f11ee178b905f0f86b0002fae83959a1c758a2a68aeca3af
Armored.cs	d01f7e6051b38f103fd39aefcfa1f0dad88d182710868ac2c040282cf3493f3a
Assets.cs	22681cfc95fec434c4ad97f566de7e28ed58f96dd41ccf02d48f708de4f19dd4
BattleLogWindow.cs	f718db9c5d4447e03ef3ee2f7ad04c663b5aeaeb4b589ba0b17aeb4599ca517d
Campaign.cs	a419e54534abf281ac54aef2d0526cb26bec8f80db22854b8462002c71a0ba0f
CampaignBuildingChecks.cs	990767ae972eeaa5dad5744d6b1a8efd8eebaa4dec2ff6cf49d673f6471e32d8
CampaignBuildings.cs	bdc6e2de268e5ed13c6b9f2badfecde6ef1d19a3cd628041d922ca4b33a02d33
CampaignChecks.cs	614895ee621c71d3702c23dd1b463900c4034bda7a1606f8b5a1bdc8d8a915b6
CampaignDirector.cs	8c002c5f7f57421e56c78066fd87c91b76b6e8e05777b22df009bf6148bfa176
CampaignFood.cs	551bd1894c23fdacf0878e0ca08b1bd0e42333d07e1a022534aa2914c023c62d
CampaignHud.cs	de12be5d4c0965087141c17e96f8bae3b86e909c65b0e9ddbebaa37d79b510a6
CampaignHudArt.cs	37a880c5994f70861e42b78fc506dc7615ee7950f9a7962a2b0c33d867a5f58e
CampaignHudDesk.cs	b0d45be49f890eed04e4dfec70fa7e28fa692aa559e5d087fc6c2c11f8e86026
CampaignMap.cs	4bbe2dece8be4b06372241db7dc40d48c39e030e5136c95afc8b2a09c2e6bbe9
CampaignModel.cs	88b1ca2340e2d845ff1f6509b3b23532095ae66c7f498c592fb64ac43a70c167
CampaignPlanner.cs	190e8a23f745c74e02dd39f67963b69c6f9097e8a86a8276186c9c8ce048fca1
CampaignStorage.cs	081ab08ec234ad6a3d06a0cfaf8e2943817f73a555108a9656f2effa45f6b3d9
Colossal.cs	58a205b4859ee52c83b645bca499a6601ebde5a6dbbdec8ef262a82e77074780
ColossalCombos.cs	4437fd505a683aab4485b4dbb661c7762b3bb206f691d93dd5c32990da58f289
ColossalMelee.cs	bbfc1ccdeec8aa4079403900925e4199abc6a3b5b1a9080b9205d8b428a82d74
ColossalSiege.cs	6f58f1e4f74f795e46ae83c9aa0350a4ee2058d5bd4de7aecf14703f8d0cb91e
CombatMath.cs	e6cafbc4f18d05cebb692936dcfb70a761e396bfcfa0bf801d7652cc6dc5857c
Commanders.cs	ac575d6545f4b2d536531badd964dc3e32cfeb850aa598c3968f12229b513e5e
Controls.cs	23be77bb67634690fa4d75584a2a5893450f41a4f4d44823bb479b9ac5461a2a
CoordinatePower.cs	b511a2c6f4fecf2a6000c770cfe663f000892d4e2d1fb3999800ac7b95e05154
Corps.cs	ed667c3685a0f020f2394126e24f8bc02eb8cea866371717ca8e28fac3795d87
CorpsDoctrine.cs	86bbab22fde8fcaff5e3de6d400dbc5a0e60ce03c68186e3d6b301c503820821
CorpsFlow.cs	db5b147be7222625a724ac2006d382c1fe7fc01461b96402997696beabb82c0c
CorpsOrders.cs	8fae0ba3e69d30abfc427a93369420c0c5e5a90d9f89d44052f351cd949d099f
CorpsRecruitment.cs	1efa20a01e3543481ca37efce05642537d6d32aac4a25977c80401c3b712c30a
Diagnostics.cs	00e9ed94d319f2590fa0d67b64cce95d0fcd5b625edcbba35bf1c5d3ad965279
DifficultyHud.cs	8d26277c8396bb8fd3dcffe57868394789f37ea399b455ae5a1d95a87e5f31ca
EffectCanvas.cs	399ba339d1111ff1605f181d579fdcbd5f1ce74f8fdb7abe31b8c10722a4e24d
Events.cs	e78b5c32b22d62987f3e9b02a83ff35e804b0cdf50d1dbce5fe00ae272ffe33c
ExpeditionBriefing.cs	2ce3f0ef569c54b4c20c9080ea273974c200f090156d0768e6288ce19e02e2bb
ExpeditionDialogue.cs	2750960791c4d1300baa41e8cb0d0fd4895ed9cd140d6da9e586faeec72f873a
Fallen.cs	a4f8b0bb5bcfa78a607e4c1fcf9235c45f201fc8b5f0bdec7988c014429c12f4
FamilyMapIcons.cs	d790a321b7bc049847503db30c67edcc5289b19e880f25eabca7fb9a746ecc43
GrappleSystem.cs	67c3ab4b6dc33fc65ff97740be04edee1576b22f1e03d1d85baa261f40dc1783
GuardGroundRoute.cs	e4c7bef9b2268110aaec5bed6b2a19f99e946fa2fb95d13627ddd7af8012795e
HeadquartersGround.cs	8cce0c1f52b537f1d9c8e90152a30b9801b136c1ecda21f1ad05bcf99141630f
HorseHerd.cs	3a3e53509481067ad90234fb99246b8225178460d21d899ff1f1c6fa31557822
HorseLogistics.cs	3086635761033a60a98b4d55c7e25becc7189cdd2c837424d66a0d55b21cdb70
Horses.cs	3d96774dc21fd73ceb83cb94d9de8e9a0950412e6f9e1e8f0b05a8facaf281e0
Hud.cs	3b8d3a8d461352d2e9a93558ffcf9cff1b0fd00ed65103b7a6dd5bdcb912b808
HumanLooks.cs	04354bc03bfb7b60dcb003289f0dbee0c732afd836ed5d016c53ebf734292566
HumanRoles.cs	036d1f37d13645944055db84404bb76c6fe8f6232c639a55ce3a463216316f5f
HuntChecks.cs	05e97e01fb837d3801c7e237826874fad8b3018190101cea3360523732196908
Levi.cs	c03215a6f259fe4b25c5c3852392a9db6e5136914da1db19dc80216586494cb0
Main.cs	9a592f3bb064a6f9ce8f38596b909e720a10735cdb72bb56bc2fc51bcaf46ac9
Motions.cs	527e48cd2af799d5a557df1b6d9e8fc5b946903b5898fdd311dac107a7e26963
OdmGeometry.cs	91f63aaf477608b4ca914665971bff78bbace6af74dbf05aa253df5a5c04d5fb
OdmTerrain.cs	49ff6147dec153c6dcbfbdc2a1ab5f5d400f713b590a022badf1e9e350848e7e
Patches.cs	8f4e0f76866dc50877fa476cb59380f4cfedafa9f18f78a53a81a944bfb72e66
Ramparts.cs	d668c782d07dd1c298a4a74b55573eaffdd00c3b3b099703b288e2c3869fff7b
RequirementsChecks.cs	53ca90223db72c18dd540186414cade400511c963d3fe549b98fcc4c6ab2bb93
Residents.cs	cac15cc18257b0bb020dcad1893f744983f2ee7c2437e02a9b502e50cbac2f91
ScenarioGates.cs	ee98844a1d19de45b923c9c558b114e743e99e4707a76dfc340d113de6ef76b0
ScenarioLayout.cs	45c3e108d2c88721737f83520ddcd424d56dee035b9809c14df094ce41f4e388
ScenarioMap.cs	798f48f5aaea2abaf737db77ada237250bfe63fe11200237c0380e46aaa08579
ScenarioPeace.cs	c07142f9510397cc1189e46969ecc3e7909ba068111c4328af580cfa5206099b
ScoutCombat.cs	be53bf2e9d0830a9f22af7fcea4ad66227ce81c7dbc1a0042d7f0e62b79619a3
ShiftEffects.cs	40b9aca974df10805134b0701a9b900958f813e582ed631fee0ceabb76bd18e6
Shifters.cs	e5922fce5bf5da740084b346cfebc8e97563a957ccb5f041d9adad1768330804
ShiftFire.cs	9bfd066c94494243d2074fd3885d58827e4e4c428647b6d964c0b0ab8698da2a
SiegeChecks.cs	139c3b2b1ed530ddafbfb8234459ec9ecbe1c4bdca8331f8b0dbc6541fc4a3a0
SiegeEvacuation.cs	7f3a5c61df8b4540d80552dee1be6db6dd06347ef388040c303efeef1b26b6b8
SiegeEvents.cs	5ba410526e250825e6eb76054a901e8df257b9a74dd49bda2c1555f663fbc28f
SiegePressure.cs	79e3607b3c18dff993b338218ca914b782f4e223d3d8aeb70d713c83e5686c76
Sounds.cs	ebd555224e57270688f23b1ec1f156569391b4ec7a40322ee0c4d9f4b124c540
SurveyExpedition.cs	1aa576f4767637b3c0521cdb7e8bbed71ae188274679548a29cfc71271798c75
SurveyFlare.cs	4de9f431b94f2c81fe3f911d1f3839dab3ea379d46083028ee5ce8fe2e7ec38f
TitanAllegiance.cs	4091a32a8b385dee654efcd2c09f406b6f49e89a0576f9bb0b1225fb83c98929
TitanAssault.cs	e40eb09d91360e90fe361af9aa9db03a2b69742353cf3f2ce8943269c323d6f1
TitanCombos.cs	4ea1e1eb73075e332f824fb0258408d799a664d1c33486065ca402d862ce1b25
TitanControlChecks.cs	0e1391a5217cdc99e5de3fd8351e15e8f14a834dec5a83c6e210c1a45f981d4a
TitanFlow.cs	8e4662f15ab3790f01c231382c32fb1d29caaa590ec2fd839ae9aeefcc6978f1
TitanFootwork.cs	44e60a742adfafa59b19453e25cac4d9ef6f411e67f306fc6729033d0e4b3ab4
TitanGrab.cs	883ec3b78a38f087c8245445de243f337e593a6d075318ca4cb9d3b86cefb3ca
TitanGrabPatches.cs	37fa24154c801b7ffc1cc19e6dfd065dc20b67e86a93f1f178a3eb32d7b8f944
TitanHeat.cs	625c47801ecabe3e63dc46d90b109a7d2c5764c737d0e6ba48a4983e0bf7fa27
TitanLooks.cs	d51e392594e4b523d3ef8873d984befa55e1faf13edd125bd7095c704f8ca61e
TitanNavigation.cs	30fafdf15bce16c9627951154fe136fe0492bb11384f80e9971ae27caa9ae8dc
TitanQueries.cs	2dbcf2b9dc74df6efb3797918ede9be07b6fd701d520a0712ad083a61b5f1118
TitanReactions.cs	5338940686c0283d7050a2f1390949f6406bf99f417a439db869d9f5c793d7d6
Titans.cs	458b82cf9573c14cffb85f5425bfefe32e36e280b6312e8e36484939b6a7db4a
TitanState.cs	6f1c39b80b011504b2446f5e840d70f8cf9df201d13cb056ce561506f3ea6e33
TitanSteam.cs	bada823a0d6cdd4ee7057e77f296c3e3ae5590c7cc0676a622d2771075c80fc4
TitanStyles.cs	f3f847331fd381c9450ad0b11fd131b77ea01617e02b3077a739e08ca41b205b
TitanTactics.cs	a3c1aa3932300824d83b1f09025477527d2294608555280cbdb46bee4d1644c5
TitanVitals.cs	0ed9fd6b76bac3a9292ab57365a1a89468726c16b7a57311f2a008da4ee355bb
TitanWilderness.cs	f6894d5a71d15f73de551ec43df4c658c29a447d462d6ac7720fd9f14edbfa50
VeteranProgress.cs	fc19c57dddba615b61b34fff5968a10b743f0492352d088e5984572077098b0b
Veterans.cs	91d5d895e7635adeca7f297898f5575283e7d0f2a2659abce8a2bef8f8ba95ad
WallCannons.cs	1b8d9c86c6571b4a198ee2883bd76e907cdab63fb7c534ff94bcea035ed725dd
WallImpact.cs	5a702d9dd32aab5c7c2dd7563641b94c2ab404e41a4a7628b8a74a9f483b18c3
WallPatrolRoute.cs	c5c2589e26abf29829a440ca516d697300e1af6f97695cec02c1a67a57da32ba
WallPlan.cs	b14bd8d85deddee0d2494567a12ba3f9af34a4910b3778f326dd59f7e1f0b770
Walls.cs	53e0e14381ec4a66bc52778953b4d458fc2b3a427b9b2ec463528b27013c94d7
";

        internal static bool Verified { get; private set; }

        internal static readonly List<string> Failures = new List<string>();

        internal static bool Check()
        {
            Failures.Clear();

            if (string.IsNullOrEmpty(Manifest) || Manifest == "DEV")
            {
                Verified = true;
                return true;
            }
            string folder = Path.Combine(Main.Folder ?? "", "Code");
            if (!Directory.Exists(folder))
            {
                Failures.Add("Code 目录不存在");
                Verified = false;
                return false;
            }

            var expected = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string row in Manifest.Split('\n'))
            {
                string line = row.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int tab = line.IndexOf('\t');
                if (tab <= 0) { Failures.Add("清单格式错误：" + line); continue; }
                expected[line.Substring(0, tab)] = line.Substring(tab + 1).Trim();
            }

            foreach (var pair in expected)
            {
                string path = Path.Combine(folder, pair.Key);
                if (!File.Exists(path)) { Failures.Add("缺失：" + pair.Key); continue; }
                string actual = Hash(File.ReadAllBytes(path));
                if (!string.Equals(actual, pair.Value, StringComparison.OrdinalIgnoreCase))
                    Failures.Add("被改动：" + pair.Key);
            }

            foreach (string file in Directory.GetFiles(folder, "*.cs"))
            {
                string name = Path.GetFileName(file);
                if (!expected.ContainsKey(name)) Failures.Add("多出：" + name);
            }

            Verified = Failures.Count == 0;
            return Verified;
        }

        internal static void Abort()
        {
            foreach (string failure in Failures) Main.LogError("AOT 防篡改校验失败 · " + failure);
            Main.LogError("AOT 模组文件已被修改，游戏将退出。");
            Application.Quit();
        }

        private static string Hash(byte[] data)
        {
            using (var sha = SHA256.Create())
            {
                byte[] digest = sha.ComputeHash(data);
                var text = new StringBuilder(digest.Length * 2);
                foreach (byte b in digest) text.Append(b.ToString("x2"));
                return text.ToString();
            }
        }
    }
}
