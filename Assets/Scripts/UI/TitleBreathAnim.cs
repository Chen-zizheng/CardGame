using UnityEngine;

// 2026-12-08 试玩后关停：主菜单整块面板的上下浮动 + 呼吸缩放 + 轻微旋转被判定为"看起来很糟"。
// 场景里的这个组件已经从 MainMenu.scene 里删掉了；脚本保留成一个空壳，
// 是为了防止编辑器里还在内存中的旧场景把它写回来之后变成 Missing Script。
// 想恢复效果：把 Update 里的实现从 git 历史里找回来，再给 MenuPanel 挂上。
public class TitleBreathAnim : MonoBehaviour
{
}
