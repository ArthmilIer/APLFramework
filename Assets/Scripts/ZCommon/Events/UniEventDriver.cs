using UnityEngine;

namespace APLFramework.Common.Event
{
	internal class UniEventDriver : MonoBehaviour
	{
		void Update()
		{
			UniEvent.Update();
		}
	}
}