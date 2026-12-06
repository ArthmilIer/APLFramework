## UI预制体绑定工具使用说明
### 菜单位置
GameObject/UI/UITool/CreateBaseUIScripts
GameObject/UI/UITool/CreateUIBaseItemScripts

### 预制体命名规范
UI分为BaseUI和BaseItem

创建的脚本类名与预制体名字相同

为了避免创建过多组件引用, 只判断根节点下的符合命名规范的物体
会生成脚本的UI: 预制体`根节点以外`的物体命名前加类型标识, 以`_`分割

例如: Btn_xx
```c#
// 控件类型映射
Dictionary<string, Type> typeMapping = new Dictionary<string, Type>
{
    {"btn", typeof(Button)},
    {"txt", typeof(Text)},
    {"img", typeof(Image)},
    {"tmp", typeof(TMPro.TMP_Text)},
    {"trans", typeof(Transform)},
    {"go", typeof(GameObject)},
    {"input", typeof(TMPro.TMP_InputField)},
    {"slider", typeof(Slider)},
    {"toggle", typeof(Toggle)},
    {"scroll", typeof(ScrollRect)},
    {"dropdown", typeof(Dropdown)},
    {"rawimg", typeof(RawImage)},
    {"canvas", typeof(Canvas)},
    {"rect", typeof(RectTransform)},
    {"anim", typeof(Animator)},
};
```
如果预制体的根节点需要绑定组件, 建议在创建同类名的partial脚本下自己添加

UI脚本的具体逻辑也放到partial脚本下
