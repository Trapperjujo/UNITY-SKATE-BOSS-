using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;

namespace BossSkate
{
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(PlayerInput))]
    public class SkateboardController : MonoBehaviour
    {
        [Header("Movement Settings")]
        public float moveSpeed = 10f;
        public float turnSpeed = 200f;
        
        [Header("Jump Settings")]
        public float jumpForce = 22f;
        public float groundCheckDistance = 0.45f;
        public LayerMask groundLayer = ~0;

        [Header("Grinding Settings")]
        public float grindSpeed = 15f;
        public float grindSnapDistance = 0.5f;
        public float grindJumpExitForce = 12f; 
        public float railHeightOffset = 0.15f;

        [Header("Trick Settings")]
        public Transform boardTransform; 
        public float trickDuration = 0.5f;

        [Header("Scoring HUD")]
        public Text scoreText; 
        public int totalScore = 0;

        private Rigidbody _rb;
        private PlayerInput _playerInput;
        private InputAction _moveAction;
        private InputAction _jumpAction;
        private InputAction _trickAction;
        private InputAction _grindAction;
        private InputAction _respawnAction;
        
        private Vector2 _moveInput;
        private Vector2 _trickInput;
        private bool _isGrounded;
        private bool _wasGroundedLastFrame = true;
        private bool _isGrinding;
        private bool _isDoingTrick;
        private Grindable _currentRail;
        private Vector3 _startPosition;
        private Quaternion _startRotation;
        private Vector3 _scoreInitialLocalPos;
        private Coroutine _popCoroutine;
        private Collider[] _myColliders;
        private Vector3 _groundNormal = Vector3.up;

        // --- COMBO & HIGH SCORE ---
        private int _currentMultiplier = 1;
        private int _comboPointsBank = 0;
        private int _highScore = 0;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _playerInput = GetComponent<PlayerInput>();

            var animator = GetComponent<Animator>();
            if (animator != null) animator.applyRootMotion = false;
            
            // Modern names replaced with universal 'velocity' for stability
            _rb.angularDamping = 15f; 
            _rb.linearDamping = 0.5f;
            _rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

            _moveAction = _playerInput.actions["Move"];
            _jumpAction = _playerInput.actions["Jump"];
            _trickAction = _playerInput.actions["Trick"];
            _grindAction = _playerInput.actions["Grind"];
            _respawnAction = _playerInput.actions["Respawn"];

            // Cache all colliders for total suppression
            _myColliders = GetComponentsInChildren<Collider>();

            if (boardTransform == null)
            {
                foreach (Transform t in GetComponentsInChildren<Transform>())
                {
                    if (t.name.ToLower().Contains("board") && t != transform)
                    {
                        boardTransform = t;
                        break;
                    }
                }
            }

            if (boardTransform != null) boardTransform.SetParent(transform);

            // AUTO-FIND HUD
            if (scoreText == null)
            {
                GameObject displayObj = GameObject.Find("ScoreDisplay");
                if (displayObj != null) scoreText = displayObj.GetComponent<Text>();
            }
            
            if (scoreText != null)
            {
                _scoreInitialLocalPos = scoreText.transform.localPosition;
                scoreText.color = new Color(scoreText.color.r, scoreText.color.g, scoreText.color.b, 0); 
            }

            _highScore = PlayerPrefs.GetInt("BossSkate_HighScore", 0);
            _startPosition = transform.position;
            _startRotation = transform.rotation;
        }

        private void OnEnable()
        {
            if (_jumpAction != null) _jumpAction.performed += OnJumpPerformed;
        }

        private void OnDisable()
        {
            if (_jumpAction != null) _jumpAction.performed -= OnJumpPerformed;
        }

        private void OnJumpPerformed(InputAction.CallbackContext context)
        {
            if (_isGrinding) ExitGrind(true);
            else if (_isGrounded) Ollie();
        }

        private void Update()
        {
            if (_moveAction != null) _moveInput = _moveAction.ReadValue<Vector2>();
            if (_trickAction != null) _trickInput = _trickAction.ReadValue<Vector2>();

            CheckGroundStatus();
            
            if (_isGrounded && !_wasGroundedLastFrame)
            {
                HandleLanding();
            }

            if (!_isGrinding && !_isGrounded && _grindAction != null && _grindAction.triggered)
            {
                CheckForGrindable();
            }

            // --- MANUAL RESPAWN (R) ---
            if (_respawnAction != null && _respawnAction.triggered)
            {
                Respawn();
            }

            if (!_isGrounded)
            {
                HandleTricks(); 
            }

            _wasGroundedLastFrame = _isGrounded;
            if (transform.position.y < -15f) Respawn();
        }

        private void HandleLanding()
        {
            if (_comboPointsBank > 0)
            {
                if (!_isDoingTrick)
                {
                    int earnedPoints = _comboPointsBank * _currentMultiplier;
                    totalScore += earnedPoints;
                    
                    if (totalScore > _highScore)
                    {
                        _highScore = totalScore;
                        PlayerPrefs.SetInt("BossSkate_HighScore", _highScore);
                        PlayerPrefs.Save();
                    }

                    if (_popCoroutine != null) StopCoroutine(_popCoroutine);
                    _popCoroutine = StartCoroutine(ScorePopRoutine(earnedPoints, _currentMultiplier, false));
                }
                else
                {
                    if (_popCoroutine != null) StopCoroutine(_popCoroutine);
                    _popCoroutine = StartCoroutine(ScorePopRoutine(0, 0, true));
                }
            }

            _comboPointsBank = 0;
            _currentMultiplier = 1;
        }

        private void HandleTricks()
        {
            if (_isDoingTrick || boardTransform == null) return;

            if (_trickInput.x < -0.5f) StartCoroutine(TrickRoutine(new Vector3(0, 0, 360), "KICKFLIP"));
            else if (_trickInput.x > 0.5f) StartCoroutine(TrickRoutine(new Vector3(0, 0, -360), "HEELFLIP"));
            else if (_trickInput.y < -0.5f) StartCoroutine(TrickRoutine(new Vector3(0, 360, 0), "360 SHOVE-IT"));
            else if (_trickInput.y > 0.5f) StartCoroutine(TrickRoutine(new Vector3(360, 360, 0), "360 FLIP"));
        }

        private IEnumerator TrickRoutine(Vector3 totalRotation, string trickName)
        {
            _isDoingTrick = true;
            Debug.Log("<color=cyan><b>SKATE TRICK:</b></color> " + trickName);
            
            Quaternion startRot = boardTransform.localRotation;
            float elapsed = 0;
            
            while (elapsed < trickDuration)
            {
                float step = (Time.deltaTime / trickDuration);
                boardTransform.Rotate(totalRotation * step, Space.Self);
                elapsed += Time.deltaTime;
                yield return null;
            }

            boardTransform.localRotation = startRot; 
            
            int points = 0;
            switch (trickName)
            {
                case "360 FLIP": points = 1000; break;
                case "KICKFLIP": points = 500; break;
                case "HEELFLIP": points = 500; break;
                case "360 SHOVE-IT": points = 250; break;
            }
            
            _comboPointsBank += points;
            _currentMultiplier++;

            if (_popCoroutine != null) StopCoroutine(_popCoroutine);
            _popCoroutine = StartCoroutine(ScorePopRoutine(points, _currentMultiplier, false));
            
            _isDoingTrick = false;
        }

        private IEnumerator ScorePopRoutine(int earnedPoints, int multiplier, bool isBail)
        {
            if (scoreText == null) yield break;

            if (isBail)
            {
                scoreText.text = "<color=red><size=40>BAIL!</size></color>";
                scoreText.color = Color.red;
            }
            else
            {
                string comboText = (multiplier > 1) ? " x" + multiplier : "";
                scoreText.text = "+" + earnedPoints.ToString() + comboText + "\n<size=20>RECORD: " + _highScore.ToString("N0") + "\nTOTAL: " + totalScore.ToString("N0") + "</size>";
                scoreText.color = Color.yellow;
            }

            scoreText.transform.localPosition = _scoreInitialLocalPos;
            scoreText.transform.localScale = Vector3.zero;
            
            Color c = scoreText.color;
            float elapsed = 0;
            float duration = 1.5f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;

                if (t < 0.2f) scoreText.transform.localScale = Vector3.Lerp(Vector3.zero, Vector3.one * 1.2f, t / 0.2f);
                else scoreText.transform.localScale = Vector3.one;

                scoreText.transform.localPosition = _scoreInitialLocalPos + Vector3.up * t * 0.5f;

                c.a = 1f - Mathf.Pow(t, 2); 
                scoreText.color = c;

                yield return null;
            }

            c.a = 0;
            scoreText.color = c;
        }

        private void LateUpdate()
        {
            if (scoreText != null && scoreText.color.a > 0.01f)
            {
                scoreText.transform.LookAt(scoreText.transform.position + Camera.main.transform.rotation * Vector3.forward,
                                           Camera.main.transform.rotation * Vector3.up);
            }
        }

        private void Respawn()
        {
            if (_isGrinding) ExitGrind(false);
            transform.position = _startPosition;
            transform.rotation = _startRotation;
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            _comboPointsBank = 0;
            _currentMultiplier = 1;
        }

        private void FixedUpdate()
        {
            if (_isGrinding) HandleGrinding();
            else
            {
                HandleMovement();
                HandleRotation();
                ApplySlopeAlignment(); // --- TILT FOR RAMPS ---
                _rb.useGravity = true;
            }
        }

        private void ApplySlopeAlignment()
        {
            if (!_isGrounded) return;

            // Tilt to match the ramp (gm-slope) - Softened for smoother flow
            Quaternion targetRot = Quaternion.FromToRotation(transform.up, _groundNormal) * transform.rotation;
            _rb.MoveRotation(Quaternion.Slerp(_rb.rotation, targetRot, Time.fixedDeltaTime * 5f));
        }

        private void CheckForGrindable()
        {
            Collider[] targets = Physics.OverlapSphere(transform.position, grindSnapDistance);
            foreach (var col in targets)
            {
                Grindable rail = col.GetComponent<Grindable>();
                if (rail != null)
                {
                    EnterGrind(rail);
                    break;
                }
            }
        }

        private void EnterGrind(Grindable rail)
        {
            _isGrinding = true;
            _currentRail = rail;
            _rb.useGravity = false;
            
            _comboPointsBank += 100;
            _currentMultiplier++;

            // Snap immediately to rail center & Y-height
            Vector3 targetPos = rail.GetClosestPointOnRail(transform.position);
            transform.position = new Vector3(targetPos.x, targetPos.y + railHeightOffset, targetPos.z);
            
            // Kill existing vertical momentum
            _rb.linearVelocity = new Vector3(_rb.linearVelocity.x, 0, _rb.linearVelocity.z);

            Vector3 grindDir = rail.GetGrindDirection(transform.forward);
            transform.rotation = Quaternion.LookRotation(grindDir, Vector3.up);
            _rb.linearVelocity = grindDir * grindSpeed;
            
            // TOTAL COLLISION IGNORE (Suppress repulsion)
            Collider railCol = rail.GetComponent<Collider>();
            foreach (var myCol in _myColliders)
            {
                if (myCol != null) Physics.IgnoreCollision(myCol, railCol, true);
            }

            Debug.Log("<color=yellow><b>GRINDING:</b></color> Magnetic Lock Engaged!");
        }

        private void HandleGrinding()
        {
            if (_currentRail == null) { ExitGrind(false); return; }
            
            if (!_currentRail.IsPositionOnRail(transform.position))
            {
                ExitGrind(true); 
                return;
            }

            _comboPointsBank += 1; 

            Vector3 grindDir = _currentRail.GetGrindDirection(transform.forward);
            _rb.linearVelocity = grindDir * grindSpeed;

            // MAGNETIC VERTICAL LOCK: Stay pinned to the rail top
            Vector3 spineTop = _currentRail.GetClosestPointOnRail(transform.position);
            Vector3 targetPos = new Vector3(spineTop.x, spineTop.y + railHeightOffset, spineTop.z);
            
            // Strongly Lerp to spine to prevent repulsion/floating
            transform.position = Vector3.Lerp(transform.position, targetPos, Time.fixedDeltaTime * 25f);
            
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(grindDir, Vector3.up), Time.fixedDeltaTime * 10f);
        }

        private void ExitGrind(bool jump)
        {
            if (_currentRail != null)
            {
                Collider railCol = _currentRail.GetComponent<Collider>();
                foreach (var myCol in _myColliders)
                {
                    if (myCol != null) Physics.IgnoreCollision(myCol, railCol, false);
                }
            }

            _isGrinding = false;
            _currentRail = null;
            _rb.useGravity = true;
            
            if (jump)
            {
                Vector3 jumpDir = Vector3.up + transform.forward * 0.2f;
                _rb.AddForce(jumpDir * grindJumpExitForce, ForceMode.Impulse);
                _currentMultiplier++;
            }
        }

        private void HandleMovement()
        {
            if (Mathf.Abs(_moveInput.y) > 0.1f)
            {
                Vector3 targetVelocity = transform.forward * _moveInput.y * moveSpeed;
                Vector3 velocityChange = targetVelocity - _rb.linearVelocity;
                velocityChange.y = 0;
                _rb.AddForce(velocityChange, ForceMode.VelocityChange);
            }
            else if (_isGrounded)
            {
                Vector3 friction = -_rb.linearVelocity * 2.5f;
                friction.y = 0;
                _rb.AddForce(friction, ForceMode.Acceleration);
            }
        }

        private void HandleRotation()
        {
            if (Mathf.Abs(_moveInput.x) > 0.1f)
            {
                float turnAmount = _moveInput.x * turnSpeed * Time.fixedDeltaTime;
                Quaternion turnRotation = Quaternion.Euler(0f, turnAmount, 0f);
                _rb.MoveRotation(_rb.rotation * turnRotation);
            }
        }

        private void Ollie()
        {
            Vector3 vel = _rb.linearVelocity;
            vel.y = 0;
            _rb.linearVelocity = vel;
            _rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
        }

        private void CheckGroundStatus()
        {
            RaycastHit hit;
            if (Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down, out hit, groundCheckDistance + 0.1f, groundLayer))
            {
                _isGrounded = true;
                _groundNormal = hit.normal;
            }
            else
            {
                _isGrounded = false;
                _groundNormal = Vector3.up;
            }
        }
    }
}
