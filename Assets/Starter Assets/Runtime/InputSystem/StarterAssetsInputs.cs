using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace StarterAssets
{
	public class StarterAssetsInputs : MonoBehaviour
	{
		[Header("Character Input Values")]
		public Vector2 move;
		public Vector2 look;
		public bool jump;
		public bool sprint;
		public bool use;
		public int items_hotbar;
		public bool interact;
		public bool slot1;
		public bool slot2;
		public bool drop;
		public bool openMenu;

		[Header("Movement Settings")]
		public bool analogMovement;

		[Header("Mouse Cursor Settings")]
		public bool cursorLocked = true;
		public bool cursorInputForLook = true;

#if ENABLE_INPUT_SYSTEM
		public void OnMove(InputValue value)
		{
			MoveInput(value.Get<Vector2>());
		}

		public void OnLook(InputValue value)
		{
			if(cursorInputForLook)
			{
				LookInput(value.Get<Vector2>());
			}
		}

		public void OnJump(InputValue value)
		{
			JumpInput(value.isPressed);
			Debug.Log("Jump: " + jump);
		}

		public void OnSprint(InputValue value)
		{
			SprintInput(value.isPressed);
						//Debug.Log("Sprint: " + sprint);

		}

		public void OnUse(InputValue value)
		{
			UseInput(value.isPressed);
			Debug.Log("Use: " + use);
		}
		public void OnDrop(InputValue value)
		{
			DropInput(value.isPressed);
			Debug.Log("G pressed");

		}
		public void OnInteract(InputValue value)
		{
			InteractInput(value.isPressed);
		}

		public void OnSlot1(InputValue value)
		{
			Slot1Input(value.isPressed);
			// Debug.Log("Slot1: " + slot1);
		}

		public void OnSlot2(InputValue value)
		{
			Slot2Input(value.isPressed);
			// Debug.Log("Slot2: " + slot2);
		}
		public void OnOpenMenu(InputValue value)
		{
			openMenu = value.isPressed;
		}
#endif


		public void MoveInput(Vector2 newMoveDirection)
		{
			move = newMoveDirection;
		} 

		public void LookInput(Vector2 newLookDirection)
		{
			look = newLookDirection;
		}

		public void JumpInput(bool newJumpState)
		{
			jump = newJumpState;
		}

		public void Slot1Input(bool newSlot1State)
		{
			slot1 = newSlot1State;
		}

		public void Slot2Input(bool newSlot2State)
		{
			slot2 = newSlot2State;
		}

		public void SprintInput(bool newSprintState)
		{
			sprint = newSprintState;
		}
		
		public void UseInput(bool newUseState)
		{	
			use = newUseState;
		}
		public void DropInput(bool newDropstate)
		{
			drop = newDropstate;
		}
		public void InteractInput(bool newInteractState)
		{
			interact = newInteractState;
		}

		private void OnApplicationFocus(bool hasFocus)
		{
			SetCursorState(cursorLocked);
		}

		private void SetCursorState(bool newState)
		{
			Cursor.lockState = newState ? CursorLockMode.Locked : CursorLockMode.None;
		}
		private void OpenMenuInput(bool newOpenMenuState)
		{
			openMenu = newOpenMenuState;
		}
	}
	
}