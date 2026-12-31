using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using Mirror;


namespace StarterAssets
{
	[RequireComponent(typeof(CharacterController))]
#if ENABLE_INPUT_SYSTEM
	[RequireComponent(typeof(PlayerInput))]
#endif
	public class FirstPersonController : NetworkBehaviour
	{
		[Header("Player")]
		[Tooltip("Move speed of the character in m/s")]
		public float MoveSpeed = 4.0f;
		[Tooltip("Sprint speed of the character in m/s")]
		public float SprintSpeed = 6.0f;
		[Tooltip("Rotation speed of the character")]
		public float RotationSpeed = 1.0f;
		[Tooltip("Acceleration and deceleration")]
		public float SpeedChangeRate = 10.0f;

		[Header("Local Player Camera")]
		[SerializeField] private Behaviour playerCinemachineCamera;

		[Header("Footsteps")]
		[SerializeField] private AudioClip footstepClip;
		[SerializeField, Range(0f, 1f)] private float footstepVolume = 0.6f;

		[Header("Jump Audio")]
		[SerializeField] private AudioClip jumpClip;
		[SerializeField, Range(0f, 1f)] private float jumpVolume = 0.8f;

		[Space(10)]
		[Tooltip("The height the player can jump")]
		public float JumpHeight = 1.2f;
		[Tooltip("The character uses its own gravity value. The engine default is -9.81f")]
		public float Gravity = -15.0f;

		[Space(10)]
		[Tooltip("Time required to pass before being able to jump again. Set to 0f to instantly jump again")]
		public float JumpTimeout = 0.1f;
		[Tooltip("Time required to pass before entering the fall state. Useful for walking down stairs")]
		public float FallTimeout = 0.15f;

		[Header("Player Grounded")]
		[Tooltip("If the character is grounded or not. Not part of the CharacterController built in grounded check")]
		public bool Grounded = true;
		[Tooltip("Useful for rough ground")]
		public float GroundedOffset = -0.14f;
		[Tooltip("The radius of the grounded check. Should match the radius of the CharacterController")]
		public float GroundedRadius = 0.5f;
		[Tooltip("What layers the character uses as ground")]
		public LayerMask GroundLayers;

		[Header("Cinemachine")]
		[Tooltip("The follow target set in the Cinemachine Virtual Camera that the camera will follow")]
		public GameObject CinemachineCameraTarget;
		[Tooltip("How far in degrees can you move the camera up")]
		public float TopClamp = 90.0f;
		[Tooltip("How far in degrees can you move the camera down")]
		public float BottomClamp = -90.0f;

		// cinemachine
		private float _cinemachineTargetPitch;
		private NetworkPlayerRole playerRole;
		private bool canControl;
		public bool CanControlBody => canControl; 

		// drone
		[SyncVar(hook = nameof(OnUsingDroneChanged))]
		private bool usingDrone;
		private GameObject _drone; // so existe no servidor

		//Animator
		private Animator animator;

		// player
		private float _speed;
		private float _rotationVelocity;
		private float _verticalVelocity;
		private float _terminalVelocity = 53.0f;

		// timeout deltatime
		private float _jumpTimeoutDelta;
		private float _fallTimeoutDelta;


#if ENABLE_INPUT_SYSTEM
		private PlayerInput _playerInput;
#endif
		private CharacterController _controller;
		private AudioSource _footstepAudioSource;
		private AudioSource _jumpAudioSource;
		private StarterAssetsInputs _input;
		private GameObject _mainCamera;
		private const float _threshold = 0.01f;

		private bool IsCurrentDeviceMouse
		{
			get
			{
#if ENABLE_INPUT_SYSTEM
				return _playerInput.currentControlScheme == "KeyboardMouse";
#else
				return false;
#endif
			}
		}

		private void Awake()
		{
			// Estas referências passaram do Start() para aqui, porque o
			// OnStartLocalPlayer pode correr antes do Start().

			playerRole = GetComponent<NetworkPlayerRole>();

			_controller = GetComponent<CharacterController>();
			_input = GetComponent<StarterAssetsInputs>();
			animator = GetComponent<Animator>();

#if ENABLE_INPUT_SYSTEM
			_playerInput = GetComponent<PlayerInput>();

			// Todos os jogadores nascem SEM input. Só o jogador local o liga
			// (OnStartLocalPlayer). Assim os jogadores dos outros não competem
			// pelo teclado/rato nesta máquina.
			_playerInput.enabled = false;
#else
			Debug.LogError("Starter Assets package is missing dependencies. Please use Tools/Starter Assets/Reinstall Dependencies to fix it");
#endif

			_footstepAudioSource = gameObject.AddComponent<AudioSource>();
			_footstepAudioSource.playOnAwake = false;
			_footstepAudioSource.clip = footstepClip;
			_footstepAudioSource.loop = true;
			_footstepAudioSource.spatialBlend = 1.0f;
			_footstepAudioSource.volume = footstepVolume;

			_jumpAudioSource = gameObject.AddComponent<AudioSource>();
			_jumpAudioSource.playOnAwake = false;
			_jumpAudioSource.spatialBlend = 1.0f;


			// get a reference to our main camera
			if (_mainCamera == null)
			{
				_mainCamera = GameObject.FindGameObjectWithTag("MainCamera");
			}

			if (playerCinemachineCamera != null)
			{
				playerCinemachineCamera.enabled = false;
			}
		}

		// Chamado do Mirror apenas na máquina do dono deste jogador
		public override void OnStartLocalPlayer()
		{
			Debug.Log("JOGADOR LOCAL INICIADO!");

			 if (playerCinemachineCamera != null)
			{
				playerCinemachineCamera.enabled = true;
			}

			ApplyControlState();

		}

		private void Start()
		{
			_jumpTimeoutDelta = JumpTimeout;
			_fallTimeoutDelta = FallTimeout;
			//EquipItem(Item.Hand);
		}

		private void OnDisable()
		{
			if (_footstepAudioSource != null)
				_footstepAudioSource.Stop();
			if (_jumpAudioSource != null)
				_jumpAudioSource.Stop();
		}

		private void Update()
		{
			// Só o jogador local calcula movimento. A posição dos outros chega pela rede (NetworkTransform).
			if (!isLocalPlayer) return;

#if ENABLE_INPUT_SYSTEM
			// Antes do canControl: com o drone ativo o corpo nao tem controlo.
			if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
				CmdToggleDrone();
#endif

			if (!canControl) return;

			JumpAndGravity();
			GroundedCheck();
			Move();
		}
		private void FixedUpdate()
		{
		}

		private void LateUpdate()
		{
			if (!isLocalPlayer || !canControl) return;

			CameraRotation();
		}

		private void GroundedCheck()
		{
			// set sphere position, with offset
			Vector3 spherePosition = new Vector3(transform.position.x, transform.position.y - GroundedOffset, transform.position.z);
			Grounded = Physics.CheckSphere(spherePosition, GroundedRadius, GroundLayers, QueryTriggerInteraction.Ignore);
		}

		private void CameraRotation()
		{
			// if there is an input
			if (_input.look.sqrMagnitude >= _threshold)
			{
				//Don't multiply mouse input by Time.deltaTime
				float deltaTimeMultiplier = IsCurrentDeviceMouse ? 1.0f : Time.deltaTime;

				_cinemachineTargetPitch += _input.look.y * RotationSpeed * deltaTimeMultiplier;
				_rotationVelocity = _input.look.x * RotationSpeed * deltaTimeMultiplier;

				// clamp our pitch rotation
				_cinemachineTargetPitch = ClampAngle(_cinemachineTargetPitch, BottomClamp, TopClamp);

				// Update Cinemachine camera target pitch
				CinemachineCameraTarget.transform.localRotation = Quaternion.Euler(_cinemachineTargetPitch, 0.0f, 0.0f);

				// rotate the player left and right
				transform.Rotate(Vector3.up * _rotationVelocity);
			}
		}

		private void Move()
		{
			// set target speed based on move speed, sprint speed and if sprint is pressed
			float targetSpeed = _input.sprint ? SprintSpeed : MoveSpeed;

			// a simplistic acceleration and deceleration designed to be easy to remove, replace, or iterate upon

			// note: Vector2's == operator uses approximation so is not floating point error prone, and is cheaper than magnitude
			// if there is no input, set the target speed to 0
			if (_input.move == Vector2.zero) targetSpeed = 0.0f;

			// Check movement directions
			bool movingForwardBackward = Mathf.Abs(_input.move.y) > 0.01f;
			bool movingSideways = Mathf.Abs(_input.move.x) > 0.01f;

			animator.SetBool("isMoving", movingForwardBackward);
			animator.SetBool("isWalkingsideways", movingSideways);

			animator.SetFloat("BackwardsWalkSpeed", _input.move.y);
			animator.SetFloat("sidewalk", _input.move.x);


			// a reference to the players current horizontal velocity
			float currentHorizontalSpeed = new Vector3(_controller.velocity.x, 0.0f, _controller.velocity.z).magnitude;

			float speedOffset = 0.1f;
			float inputMagnitude = _input.analogMovement ? _input.move.magnitude : 1f;

			// accelerate or decelerate to target speed
			if (currentHorizontalSpeed < targetSpeed - speedOffset || currentHorizontalSpeed > targetSpeed + speedOffset)
			{
				// creates curved result rather than a linear one giving a more organic speed change
				// note T in Lerp is clamped, so we don't need to clamp our speed
				_speed = Mathf.Lerp(currentHorizontalSpeed, targetSpeed * inputMagnitude, Time.deltaTime * SpeedChangeRate);

				// round speed to 3 decimal places
				_speed = Mathf.Round(_speed * 1000f) / 1000f;
			}
			else
			{
				_speed = targetSpeed;
			}

			// normalise input direction
			Vector3 inputDirection = new Vector3(_input.move.x, 0.0f, _input.move.y).normalized;

			// note: Vector2's != operator uses approximation so is not floating point error prone, and is cheaper than magnitude
			// if there is a move input rotate player when the player is moving
			if (_input.move != Vector2.zero)
			{
				// move
				inputDirection = transform.right * _input.move.x + transform.forward * _input.move.y;
			}

			// move the player
			_controller.Move(inputDirection.normalized * (_speed * Time.deltaTime) + new Vector3(0.0f, _verticalVelocity, 0.0f) * Time.deltaTime);
			UpdateFootsteps();
		}

		private void UpdateFootsteps()
		{
			Vector3 horizontalVelocity = _controller.velocity;
			horizontalVelocity.y = 0f;

			bool isWalking = _controller.isGrounded &&
				horizontalVelocity.sqrMagnitude > _threshold * _threshold;

			if (isWalking && footstepClip != null)
			{
				if (!_footstepAudioSource.isPlaying)
					_footstepAudioSource.Play();
			}
			else if (_footstepAudioSource.isPlaying)
			{
				_footstepAudioSource.Stop();
			}
		}

		private void JumpAndGravity()

		{
			if (Grounded)
			{
				// reset the fall timeout timer
				_fallTimeoutDelta = FallTimeout;

				// stop our velocity dropping infinitely when grounded
				if (_verticalVelocity < 0.0f)
				{
					_verticalVelocity = -2f;
				}

				// Jump
				if (_input.jump && _jumpTimeoutDelta <= 0.0f)
				{
					// the square root of H * -2 * G = how much velocity needed to reach desired height
					_verticalVelocity = Mathf.Sqrt(JumpHeight * -2f * Gravity);
					if (jumpClip != null)
						_jumpAudioSource.PlayOneShot(jumpClip, jumpVolume);
				}

				// jump timeout
				if (_jumpTimeoutDelta >= 0.0f)
				{
					_jumpTimeoutDelta -= Time.deltaTime;
				}
			}
			else
			{
				// reset the jump timeout timer
				_jumpTimeoutDelta = JumpTimeout;

				// fall timeout
				if (_fallTimeoutDelta >= 0.0f)
				{
					_fallTimeoutDelta -= Time.deltaTime;
				}

				// if we are not grounded, do not jump
				_input.jump = false;
			}

			// apply gravity over time if under terminal (multiply by delta time twice to linearly speed up over time)
			if (_verticalVelocity < _terminalVelocity)
			{
				_verticalVelocity += Gravity * Time.deltaTime;
			}
		}

		private static float ClampAngle(float lfAngle, float lfMin, float lfMax)
		{
			if (lfAngle < -360f) lfAngle += 360f;
			if (lfAngle > 360f) lfAngle -= 360f;
			return Mathf.Clamp(lfAngle, lfMin, lfMax);
		}

		private void OnDrawGizmosSelected()
		{
			Color transparentGreen = new Color(0.0f, 1.0f, 0.0f, 0.35f);
			Color transparentRed = new Color(1.0f, 0.0f, 0.0f, 0.35f);

			if (Grounded) Gizmos.color = transparentGreen;
			else Gizmos.color = transparentRed;

			// when selected, draw a gizmo in the position of, and matching radius of, the grounded collider
			Gizmos.DrawSphere(new Vector3(transform.position.x, transform.position.y - GroundedOffset, transform.position.z), GroundedRadius);
		}
		[Command]
		private void CmdToggleDrone()
		{
			if (TryGetComponent(out PickItemsScript picker))
                picker.ReleaseObject();
				
			if (usingDrone)
			{
				ParkDrone();
				return;
			}

			// O servidor valida: so um Cleaner que se possa mexer.
			NetworkRoundManager round = NetworkRoundManager.Instance;
			if (round == null || playerRole == null || playerRole.team != 1 || !playerRole.canMove)
				return;

			// Se o drone caiu para fora do mapa, cria-se outro.
			if (_drone != null && _drone.transform.position.y < transform.position.y - 20f)
			{
				NetworkServer.Destroy(_drone);
				_drone = null;
			}

			// O drone so nasce na primeira vez; depois e sempre o mesmo.
			if (_drone == null)
			{
				GameObject prefab = round.DronePrefab;
				if (prefab == null || !prefab.TryGetComponent(out DroneOnlineController _))
				{
					Debug.LogError("Falta o Drone Prefab (com DroneOnlineController) no NetworkRoundManager.");
					return;
				}

				GameObject spawnObj = GameObject.Find("DroneSpawnPoint");
				
				Vector3 spawnPos;
                Quaternion spawnRot;

				if (spawnObj != null)
				{
					spawnPos = spawnObj.transform.position;
					spawnRot = spawnObj.transform.rotation;
					Debug.Log("[DRONE] A nascer no ponto fixo: " + spawnPos);
				}
				else
				{
					spawnPos = transform.position + transform.forward + Vector3.up * round.DroneSpawnHeight;
					spawnRot = transform.rotation;
					Debug.LogWarning("[DRONE] Objeto 'DroneSpawnPoint' não encontrado na cena! A nascer à frente do jogador.");

				}
				
				
                _drone = Instantiate(prefab, spawnPos, spawnRot);
				// O drone pertence a ligacao deste Cleaner; o jogador continua a ser o corpo.
				NetworkServer.Spawn(_drone, connectionToClient);
			}

			_drone.GetComponent<DroneOnlineController>().SetInUse(true);
			usingDrone = true;
		}

		[Server]
		public void ParkDrone()
		{
			if (_drone != null)
				_drone.GetComponent<DroneOnlineController>().SetInUse(false);

			usingDrone = false;
		}

		private void OnUsingDroneChanged(bool oldValue, bool newValue)
		{
			ApplyControlState();
		}

		public void RefreshControlState()
		{
			ApplyControlState();
		}

		private void ApplyControlState()
		{
			if (!isLocalPlayer)
				return;

			NetworkRoundManager round = NetworkRoundManager.Instance;

			bool roundRunning = round != null &&
				(round.phase == OnlineRoundPhase.Cleanup ||
				 round.phase == OnlineRoundPhase.Investigation);

			bool roleAllowsMovement =
				playerRole != null && playerRole.canMove;

			canControl = roleAllowsMovement && roundRunning && !usingDrone;

			// Com o drone ativo, a camara do corpo desliga-se.
			if (playerCinemachineCamera != null)
				playerCinemachineCamera.enabled = !usingDrone;

			Debug.Log("===== PLAYER CONTROL DEBUG =====");
			Debug.Log("Is Local Player: " + isLocalPlayer);
			Debug.Log("NetworkRoundManager Exists: " + (round != null));
			Debug.Log("PlayerRole Exists: " + (playerRole != null));

			if (round != null)
				Debug.Log("Current Phase: " + round.phase);

			if (playerRole != null)
				Debug.Log("Can Move: " + playerRole.canMove);

			Debug.Log("Round Running: " + roundRunning);
			Debug.Log("Can Control: " + canControl);
			Debug.Log("================================");

#if ENABLE_INPUT_SYSTEM
			if (_playerInput != null)
				_playerInput.enabled = canControl;
#endif

			//if (_controller != null)
			//	_controller.enabled = canControl;

			if (!canControl)
			{
				_speed = 0f;
				_verticalVelocity = 0f;

				// Evita que o corpo fique a "andar" ou retome input antigo.
				if (_input != null)
				{
					_input.move = Vector2.zero;
					_input.look = Vector2.zero;
					_input.jump = false;
					_input.sprint = false;
				}

				if (animator != null)
				{
					animator.SetBool("isMoving", false);
					animator.SetBool("isWalkingsideways", false);
				}

				if (_footstepAudioSource != null)
					_footstepAudioSource.Stop();
			}
		}
	}
}

/*using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using Mirror;


namespace StarterAssets
{
	[RequireComponent(typeof(CharacterController))]
#if ENABLE_INPUT_SYSTEM
	[RequireComponent(typeof(PlayerInput))]
#endif
	public class FirstPersonController : NetworkBehaviour
	{
		[Header("Player")]
		[Tooltip("Move speed of the character in m/s")]
		public float MoveSpeed = 4.0f;
		[Tooltip("Sprint speed of the character in m/s")]
		public float SprintSpeed = 6.0f;
		[Tooltip("Rotation speed of the character")]
		public float RotationSpeed = 1.0f;
		[Tooltip("Acceleration and deceleration")]
		public float SpeedChangeRate = 10.0f;

		[Header("Local Player Camera")]
		[SerializeField] private Behaviour playerCinemachineCamera;

		[Header("Footsteps")]
		[SerializeField] private AudioClip footstepClip;
		[SerializeField, Range(0f, 1f)] private float footstepVolume = 0.6f;

		[Header("Jump Audio")]
		[SerializeField] private AudioClip jumpClip;
		[SerializeField, Range(0f, 1f)] private float jumpVolume = 0.8f;

		[Space(10)]
		[Tooltip("The height the player can jump")]
		public float JumpHeight = 1.2f;
		[Tooltip("The character uses its own gravity value. The engine default is -9.81f")]
		public float Gravity = -15.0f;

		[Space(10)]
		[Tooltip("Time required to pass before being able to jump again. Set to 0f to instantly jump again")]
		public float JumpTimeout = 0.1f;
		[Tooltip("Time required to pass before entering the fall state. Useful for walking down stairs")]
		public float FallTimeout = 0.15f;

		[Header("Player Grounded")]
		[Tooltip("If the character is grounded or not. Not part of the CharacterController built in grounded check")]
		public bool Grounded = true;
		[Tooltip("Useful for rough ground")]
		public float GroundedOffset = -0.14f;
		[Tooltip("The radius of the grounded check. Should match the radius of the CharacterController")]
		public float GroundedRadius = 0.5f;
		[Tooltip("What layers the character uses as ground")]
		public LayerMask GroundLayers;

		[Header("Cinemachine")]
		[Tooltip("The follow target set in the Cinemachine Virtual Camera that the camera will follow")]
		public GameObject CinemachineCameraTarget;
		[Tooltip("How far in degrees can you move the camera up")]
		public float TopClamp = 90.0f;
		[Tooltip("How far in degrees can you move the camera down")]
		public float BottomClamp = -90.0f;

		// cinemachine
		private float _cinemachineTargetPitch;
		private NetworkPlayerRole playerRole;
		private bool canControl;

		//Animator
		private Animator animator;

		// player
		private float _speed;
		private float _rotationVelocity;
		private float _verticalVelocity;
		private float _terminalVelocity = 53.0f;

		// timeout deltatime
		private float _jumpTimeoutDelta;
		private float _fallTimeoutDelta;


#if ENABLE_INPUT_SYSTEM
		private PlayerInput _playerInput;
#endif
		private CharacterController _controller;
		private AudioSource _footstepAudioSource;
		private AudioSource _jumpAudioSource;
		private StarterAssetsInputs _input;
		private GameObject _mainCamera;
		private const float _threshold = 0.01f;

		private bool IsCurrentDeviceMouse
		{
			get
			{
#if ENABLE_INPUT_SYSTEM
				return _playerInput.currentControlScheme == "KeyboardMouse";
#else
				return false;
#endif
			}
		}

		private void Awake()
		{
			// Estas referências passaram do Start() para aqui, porque o
			// OnStartLocalPlayer pode correr antes do Start().

			playerRole = GetComponent<NetworkPlayerRole>();

			_controller = GetComponent<CharacterController>();
			_input = GetComponent<StarterAssetsInputs>();
			animator = GetComponent<Animator>();

#if ENABLE_INPUT_SYSTEM
			_playerInput = GetComponent<PlayerInput>();

			// Todos os jogadores nascem SEM input. Só o jogador local o liga
			// (OnStartLocalPlayer). Assim os jogadores dos outros não competem
			// pelo teclado/rato nesta máquina.
			_playerInput.enabled = false;
#else
			Debug.LogError("Starter Assets package is missing dependencies. Please use Tools/Starter Assets/Reinstall Dependencies to fix it");
#endif

			_footstepAudioSource = gameObject.AddComponent<AudioSource>();
			_footstepAudioSource.playOnAwake = false;
			_footstepAudioSource.clip = footstepClip;
			_footstepAudioSource.loop = true;
			_footstepAudioSource.spatialBlend = 1.0f;
			_footstepAudioSource.volume = footstepVolume;

			_jumpAudioSource = gameObject.AddComponent<AudioSource>();
			_jumpAudioSource.playOnAwake = false;
			_jumpAudioSource.spatialBlend = 1.0f;


			// get a reference to our main camera
			if (_mainCamera == null)
			{
				_mainCamera = GameObject.FindGameObjectWithTag("MainCamera");
			}

			if (playerCinemachineCamera != null)
			{
				playerCinemachineCamera.enabled = false;
			}
		}

		// Chamado do Mirror apenas na máquina do dono deste jogador
		public override void OnStartLocalPlayer()
		{
			Debug.Log("JOGADOR LOCAL INICIADO!");

			 if (playerCinemachineCamera != null)
			{
				playerCinemachineCamera.enabled = true;
			}

			ApplyControlState();

		}

		private void Start()
		{
			_jumpTimeoutDelta = JumpTimeout;
			_fallTimeoutDelta = FallTimeout;
			//EquipItem(Item.Hand);
		}

		private void OnDisable()
		{
			if (_footstepAudioSource != null)
				_footstepAudioSource.Stop();
			if (_jumpAudioSource != null)
				_jumpAudioSource.Stop();
		}

		private void Update()
		{
			// Só o jogador local calcula movimento. A posição dos outros chega pela rede (NetworkTransform).
			if (!isLocalPlayer || !canControl) return;

			JumpAndGravity();
			GroundedCheck();
			Move();
		}
		private void FixedUpdate()
		{
		}

		private void LateUpdate()
		{
			if (!isLocalPlayer || !canControl) return;

			CameraRotation();
		}

		private void GroundedCheck()
		{
			// set sphere position, with offset
			Vector3 spherePosition = new Vector3(transform.position.x, transform.position.y - GroundedOffset, transform.position.z);
			Grounded = Physics.CheckSphere(spherePosition, GroundedRadius, GroundLayers, QueryTriggerInteraction.Ignore);
		}

		private void CameraRotation()
		{
			// if there is an input
			if (_input.look.sqrMagnitude >= _threshold)
			{
				//Don't multiply mouse input by Time.deltaTime
				float deltaTimeMultiplier = IsCurrentDeviceMouse ? 1.0f : Time.deltaTime;

				_cinemachineTargetPitch += _input.look.y * RotationSpeed * deltaTimeMultiplier;
				_rotationVelocity = _input.look.x * RotationSpeed * deltaTimeMultiplier;

				// clamp our pitch rotation
				_cinemachineTargetPitch = ClampAngle(_cinemachineTargetPitch, BottomClamp, TopClamp);

				// Update Cinemachine camera target pitch
				CinemachineCameraTarget.transform.localRotation = Quaternion.Euler(_cinemachineTargetPitch, 0.0f, 0.0f);

				// rotate the player left and right
				transform.Rotate(Vector3.up * _rotationVelocity);
			}
		}

		private void Move()
		{
			// set target speed based on move speed, sprint speed and if sprint is pressed
			float targetSpeed = _input.sprint ? SprintSpeed : MoveSpeed;

			// a simplistic acceleration and deceleration designed to be easy to remove, replace, or iterate upon

			// note: Vector2's == operator uses approximation so is not floating point error prone, and is cheaper than magnitude
			// if there is no input, set the target speed to 0
			if (_input.move == Vector2.zero) targetSpeed = 0.0f;

			// Check movement directions
			bool movingForwardBackward = Mathf.Abs(_input.move.y) > 0.01f;
			bool movingSideways = Mathf.Abs(_input.move.x) > 0.01f;

			animator.SetBool("isMoving", movingForwardBackward);
			animator.SetBool("isWalkingsideways", movingSideways);

			animator.SetFloat("BackwardsWalkSpeed", _input.move.y);
			animator.SetFloat("sidewalk", _input.move.x);


			// a reference to the players current horizontal velocity
			float currentHorizontalSpeed = new Vector3(_controller.velocity.x, 0.0f, _controller.velocity.z).magnitude;

			float speedOffset = 0.1f;
			float inputMagnitude = _input.analogMovement ? _input.move.magnitude : 1f;

			// accelerate or decelerate to target speed
			if (currentHorizontalSpeed < targetSpeed - speedOffset || currentHorizontalSpeed > targetSpeed + speedOffset)
			{
				// creates curved result rather than a linear one giving a more organic speed change
				// note T in Lerp is clamped, so we don't need to clamp our speed
				_speed = Mathf.Lerp(currentHorizontalSpeed, targetSpeed * inputMagnitude, Time.deltaTime * SpeedChangeRate);

				// round speed to 3 decimal places
				_speed = Mathf.Round(_speed * 1000f) / 1000f;
			}
			else
			{
				_speed = targetSpeed;
			}

			// normalise input direction
			Vector3 inputDirection = new Vector3(_input.move.x, 0.0f, _input.move.y).normalized;

			// note: Vector2's != operator uses approximation so is not floating point error prone, and is cheaper than magnitude
			// if there is a move input rotate player when the player is moving
			if (_input.move != Vector2.zero)
			{
				// move
				inputDirection = transform.right * _input.move.x + transform.forward * _input.move.y;
			}

			// move the player
			_controller.Move(inputDirection.normalized * (_speed * Time.deltaTime) + new Vector3(0.0f, _verticalVelocity, 0.0f) * Time.deltaTime);
			UpdateFootsteps();
		}

		private void UpdateFootsteps()
		{
			Vector3 horizontalVelocity = _controller.velocity;
			horizontalVelocity.y = 0f;

			bool isWalking = _controller.isGrounded &&
				horizontalVelocity.sqrMagnitude > _threshold * _threshold;

			if (isWalking && footstepClip != null)
			{
				if (!_footstepAudioSource.isPlaying)
					_footstepAudioSource.Play();
			}
			else if (_footstepAudioSource.isPlaying)
			{
				_footstepAudioSource.Stop();
			}
		}

		private void JumpAndGravity()

		{
			if (Grounded)
			{
				// reset the fall timeout timer
				_fallTimeoutDelta = FallTimeout;

				// stop our velocity dropping infinitely when grounded
				if (_verticalVelocity < 0.0f)
				{
					_verticalVelocity = -2f;
				}

				// Jump
				if (_input.jump && _jumpTimeoutDelta <= 0.0f)
				{
					// the square root of H * -2 * G = how much velocity needed to reach desired height
					_verticalVelocity = Mathf.Sqrt(JumpHeight * -2f * Gravity);
					if (jumpClip != null)
						_jumpAudioSource.PlayOneShot(jumpClip, jumpVolume);
				}

				// jump timeout
				if (_jumpTimeoutDelta >= 0.0f)
				{
					_jumpTimeoutDelta -= Time.deltaTime;
				}
			}
			else
			{
				// reset the jump timeout timer
				_jumpTimeoutDelta = JumpTimeout;

				// fall timeout
				if (_fallTimeoutDelta >= 0.0f)
				{
					_fallTimeoutDelta -= Time.deltaTime;
				}

				// if we are not grounded, do not jump
				_input.jump = false;
			}

			// apply gravity over time if under terminal (multiply by delta time twice to linearly speed up over time)
			if (_verticalVelocity < _terminalVelocity)
			{
				_verticalVelocity += Gravity * Time.deltaTime;
			}
		}

		private static float ClampAngle(float lfAngle, float lfMin, float lfMax)
		{
			if (lfAngle < -360f) lfAngle += 360f;
			if (lfAngle > 360f) lfAngle -= 360f;
			return Mathf.Clamp(lfAngle, lfMin, lfMax);
		}

		private void OnDrawGizmosSelected()
		{
			Color transparentGreen = new Color(0.0f, 1.0f, 0.0f, 0.35f);
			Color transparentRed = new Color(1.0f, 0.0f, 0.0f, 0.35f);

			if (Grounded) Gizmos.color = transparentGreen;
			else Gizmos.color = transparentRed;

			// when selected, draw a gizmo in the position of, and matching radius of, the grounded collider
			Gizmos.DrawSphere(new Vector3(transform.position.x, transform.position.y - GroundedOffset, transform.position.z), GroundedRadius);
		}
		public void RefreshControlState()
		{
			ApplyControlState();
		}

		private void ApplyControlState()
		{
			if (!isLocalPlayer)
				return;

			NetworkRoundManager round = NetworkRoundManager.Instance;

			bool roundRunning = round != null &&
				(round.phase == OnlineRoundPhase.Cleanup ||
				 round.phase == OnlineRoundPhase.Investigation);

			bool roleAllowsMovement =
				playerRole != null && playerRole.canMove;

			canControl = roleAllowsMovement && roundRunning;

			Debug.Log("===== PLAYER CONTROL DEBUG =====");
			Debug.Log("Is Local Player: " + isLocalPlayer);
			Debug.Log("NetworkRoundManager Exists: " + (round != null));
			Debug.Log("PlayerRole Exists: " + (playerRole != null));

			if (round != null)
				Debug.Log("Current Phase: " + round.phase);

			if (playerRole != null)
				Debug.Log("Can Move: " + playerRole.canMove);

			Debug.Log("Round Running: " + roundRunning);
			Debug.Log("Can Control: " + canControl);
			Debug.Log("================================");

#if ENABLE_INPUT_SYSTEM
			if (_playerInput != null)
				_playerInput.enabled = canControl;
#endif

			if (_controller != null)
				_controller.enabled = canControl;

			if (!canControl)
			{
				_speed = 0f;
				_verticalVelocity = 0f;

				if (_footstepAudioSource != null)
					_footstepAudioSource.Stop();
			}
		}
	}
}*/