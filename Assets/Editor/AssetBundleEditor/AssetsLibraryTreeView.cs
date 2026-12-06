using System.Collections;
using System.Collections.Generic;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace APLFramework.Common.ZEditor
{
    public class AssetsLibraryTreeView : TreeView
    {
        public AssetsLibraryTreeView(TreeViewState state) : base(state)
        {
            Reload();
        }

        protected override TreeViewItem BuildRoot()
        {
            var root = new TreeViewItem(0, -1, "Root");

            root.AddChild(new TreeViewItem(1, 0, "UI"));
            root.AddChild(new TreeViewItem(2, 0, "Scene"));

            SetupDepthsFromParentsAndChildren(root);

            return root;
        }
    }
}
