using System;
using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine.TestTools;
namespace Kurumi.Integration.Tests
{
    public sealed class Stage2IntegrationTests
    {
        // Only our new PUBLIC entry points are invoked across the asmdef boundary.
        // All original-system inspection uses typed public APIs, never private reflection.
        private static Type Driver => Type.GetType("Kurumi.Integration.Validation.IntegrationRegressionScenarios, Assembly-CSharp", true);
        private static IEnumerator Scenario(string name, string scene)
        {
            Driver.GetMethod("EnsureIsolatedCopy").Invoke(null, null);
            EditorSceneManager.OpenScene("Assets/Scenes/" + scene + ".unity", OpenSceneMode.Single);
            Driver.GetMethod("ConfigureBeforePlay").Invoke(null, new object[] { name });
            yield return new EnterPlayMode();
            yield return null;
            yield return null;
            yield return (IEnumerator)Driver.GetMethod("Run").Invoke(null, new object[] { name });
        }
        [UnityTest] public IEnumerator Merge_ConfigurationAndDayButton() => Scenario("merge-config", "CardTest_Stage2Integration");
        [UnityTest] public IEnumerator Merge_Stage3ItemsAndPersistentEvents() => Scenario("merge-stage3", "CardTest_Stage2Integration");
        [UnityTest] public IEnumerator Merge_BEconomyWorkShopBagDebt() => Scenario("merge-economy", "CardTest_Stage2Integration");
        [UnityTest] public IEnumerator Merge_BVictoryAndRestart() => Scenario("merge-result-victory", "CardTest_Stage2Integration");
        [UnityTest] public IEnumerator Merge_BBankruptcySettlementAndRestart() => Scenario("merge-result-bankrupt", "CardTest_Stage2Integration");
        [UnityTest] public IEnumerator T03_DefaultResourcesAndPlacement() => Scenario("default", "CardTest_Stage2Integration");
        [UnityTest] public IEnumerator T03_TrueEventAndSamplingOrder() => Scenario("true-order", "CardTest_Stage2Integration");
        [UnityTest] public IEnumerator T03_FalseEvent() => Scenario("false", "CardTest_Stage2Integration");
        [UnityTest] public IEnumerator T03_ProbabilityMagnitudeBounds() => Scenario("bounds", "CardTest_Stage2Integration");
        [UnityTest] public IEnumerator T03_ExclusiveBranches() => Scenario("branches", "CardTest_Stage2Integration");
        [UnityTest] public IEnumerator T03_MultiSlotAdvance() => Scenario("multi-slot", "CardTest_Stage2Integration");
        [UnityTest] public IEnumerator T03_InsertLimit() => Scenario("insert-limit", "CardTest_Stage2Integration");
        [UnityTest] public IEnumerator T03_ActiveLimit() => Scenario("active-limit", "CardTest_Stage2Integration");
        [UnityTest] public IEnumerator T03_NewEventLimit() => Scenario("new-limit", "CardTest_Stage2Integration");
        [UnityTest] public IEnumerator T03_PersistentBulletinSelection() => Scenario("bulletins", "CardTest_Stage2Integration");
        [UnityTest] public IEnumerator T04_CrossDayEventAndReadPurchaseState() => Scenario("cross-day", "CardTest_Stage2Integration");
        [UnityTest] public IEnumerator T04_EndingsAndClockCounts() => Scenario("endings", "CardTest_Stage2Integration");
        [UnityTest] public IEnumerator T05_TradingAndAssetUI() => Scenario("trading", "CardTest_Stage2Integration");
        [UnityTest] public IEnumerator T05_ReadersPaymentsScrollAndMask() => Scenario("readers", "CardTest_Stage2Integration");
        [UnityTest] public IEnumerator T05_OriginalCardTest() => Scenario("original-card", "CardTest");
        [UnityTest] public IEnumerator T05_OriginalAStage2() => Scenario("original-a2", "CardTest_AStage2");
        [UnityTest] public IEnumerator T05_OriginalPrice() => Scenario("original-price", "Price");
        [UnityTearDown] public IEnumerator LeavePlayMode()
        {
            if (UnityEditor.EditorApplication.isPlaying) yield return new ExitPlayMode();
        }
    }
}
