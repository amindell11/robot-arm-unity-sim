using UnityEngine;

public class Ball_Toss : MonoBehaviour
{
    [Header("Configuration")]
    public GameObject ballPrefab;
    public Transform robotTarget;
    public Vector3 robotCenterOffset = Vector3.zero;

    [Header("Spawn Parameters")]
    public float catchRadius = 2f;
    public float minRange = 5f;
    public float maxRange = 15f;
    [Tooltip("Maximum heading offset in degrees from the Z axis")]
    public float maxHeadingOffset = 30f;
    public float minLaunchAngle = 45f;
    public float maxLaunchAngle = 75f;
    public float spawnTime = 3f;
    public bool useHighArc = true;

    private float timeSinceLastSpawn;
    
    // Debug/Gizmo data
    private Vector3 lastSpawnPos;
    private Vector3 lastTargetPos;
    private Vector3 lastLaunchVelocity;
    private bool hasSpawned = false;

    void Start()
    {
        timeSinceLastSpawn = spawnTime; // Spawn immediately on start
    }

    void Update()
    {
        timeSinceLastSpawn += Time.deltaTime;
        Debug.Log($"[Ball_Toss] Time since last spawn: {timeSinceLastSpawn:F2}s");
        if (timeSinceLastSpawn >= spawnTime)
        {
            Debug.Log($"[Ball_Toss] Attempting to spawn ball");
            AttemptSpawn();
            timeSinceLastSpawn = 0f;
        }
    }

    void AttemptSpawn()
    {
        if (ballPrefab == null) return;

        // 1. Determine Target Position
        Vector3 center = robotTarget != null ? robotTarget.position : Vector3.zero;
        center += robotCenterOffset;
        
        // Random point within circle on XZ plane
        Vector2 randomCircle = Random.insideUnitCircle * catchRadius;
        Vector3 targetPos = center + new Vector3(randomCircle.x, 0, randomCircle.y);

        // 2. Determine Spawner Position (relative to robot Z axis)
        float range = Random.Range(minRange, maxRange);
        float headingAngle = Random.Range(-maxHeadingOffset, maxHeadingOffset);
        
        // Convert heading to direction. Assuming robot faces +Z.
        // If robotTarget has rotation, we should respect it.
        Quaternion headingRot = Quaternion.Euler(0, headingAngle, 0);
        Vector3 forward = robotTarget != null ? robotTarget.forward : Vector3.forward;
        Vector3 spawnDirection = headingRot * forward;
        
        Vector3 spawnPos = center + (spawnDirection.normalized * range);
        // Ensure spawner is at the correct height? 
        // The plan implies the spawner moves relative to the robot.
        // Let's assume spawner stays at its current Y or uses the calculated XZ position + some Y.
        // The prompt says: "together, the range and heading define the position of the spawner relative to the robot on the xz plane"
        // I will keep the spawner's current Y height for now, but update X and Z.
        spawnPos.y = transform.position.y;
        transform.position = spawnPos; // Move the spawner object itself

        // 3. Choose Launch Angle
        float angle = Random.Range(minLaunchAngle, maxLaunchAngle);

        // 4. Solve Ballistics
        Vector3? launchVelocity = SolveBallistics(spawnPos, targetPos, angle);

        if (launchVelocity.HasValue)
        {
            SpawnBall(spawnPos, launchVelocity.Value);
            
            // Update Debug Data
            lastSpawnPos = spawnPos;
            lastTargetPos = targetPos;
            lastLaunchVelocity = launchVelocity.Value;
            hasSpawned = true;

            Debug.Log($"[Ball_Toss] Spawned Ball! Range: {range:F2}m, Heading: {headingAngle:F2}°, Angle: {angle:F2}°, Target: {targetPos}");
        }
        else
        {
            Debug.LogWarning($"[Ball_Toss] Failed to solve ballistics. Range: {range:F2}m, Angle: {angle:F2}°.");
        }
    }

    void SpawnBall(Vector3 position, Vector3 velocity)
    {
        GameObject ball = Instantiate(ballPrefab, position, Quaternion.identity);
        Rigidbody rb = ball.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = velocity;
        }
    }

    private void OnDrawGizmos()
    {
        Vector3 center = robotTarget != null ? robotTarget.position : Vector3.zero;
        center += robotCenterOffset;

        // 1. Draw Catch Zone
        Gizmos.color = new Color(0, 1, 0, 0.3f);
        Gizmos.DrawSphere(center, catchRadius);
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(center, catchRadius);

        // 2. Draw Release Zone (Arc sector)
        Vector3 forward = robotTarget != null ? robotTarget.forward : Vector3.forward;
        Gizmos.color = Color.yellow;
        
        // Draw arc segments
        int segments = 20;
        float angleStep = (maxHeadingOffset * 2) / segments;
        Vector3 prevMinPoint = Vector3.zero;
        Vector3 prevMaxPoint = Vector3.zero;

        for (int i = 0; i <= segments; i++)
        {
            float currentAngle = -maxHeadingOffset + (i * angleStep);
            Quaternion rot = Quaternion.Euler(0, currentAngle, 0);
            Vector3 dir = rot * forward;

            Vector3 minP = center + dir * minRange;
            Vector3 maxP = center + dir * maxRange;

            // We assume the spawner maintains its Y height relative to the robot center for visualization
            // or just draw at the center's Y level for clarity.
            minP.y = transform.position.y; 
            maxP.y = transform.position.y;

            Gizmos.DrawLine(minP, maxP);

            if (i > 0)
            {
                Gizmos.DrawLine(prevMinPoint, minP);
                Gizmos.DrawLine(prevMaxPoint, maxP);
            }

            prevMinPoint = minP;
            prevMaxPoint = maxP;
        }

        // Connect the sides of the sector
        Quaternion minRot = Quaternion.Euler(0, -maxHeadingOffset, 0);
        Quaternion maxRot = Quaternion.Euler(0, maxHeadingOffset, 0);
        Vector3 minDir = minRot * forward;
        Vector3 maxDir = maxRot * forward;
        
        Vector3 innerMin = center + minDir * minRange; innerMin.y = transform.position.y;
        Vector3 outerMin = center + minDir * maxRange; outerMin.y = transform.position.y;
        Vector3 innerMax = center + maxDir * minRange; innerMax.y = transform.position.y;
        Vector3 outerMax = center + maxDir * maxRange; outerMax.y = transform.position.y;

        Gizmos.DrawLine(innerMin, outerMin);
        Gizmos.DrawLine(innerMax, outerMax);

        // 3. Draw Planned Trajectory & Spawn Location
        if (hasSpawned)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawSphere(lastTargetPos, 0.2f);
            Gizmos.DrawWireSphere(lastSpawnPos, 0.3f);
            
            // Simulate trajectory
            Gizmos.color = Color.cyan;
            Vector3 currentPos = lastSpawnPos;
            Vector3 currentVel = lastLaunchVelocity;
            float step = 0.05f;
            Vector3 gravity = Physics.gravity;

            for (float t = 0; t < 5f; t += step) // Draw 5 seconds of path
            {
                Vector3 nextPos = currentPos + currentVel * step + 0.5f * gravity * step * step;
                currentVel += gravity * step;
                
                Gizmos.DrawLine(currentPos, nextPos);
                currentPos = nextPos;

                if (currentPos.y < lastTargetPos.y - 1f) break; // Stop drawing if below target
            }
        }
    }

    /// <summary>
    /// Solves for the launch velocity to hit a target given a fixed launch angle.
    /// </summary>
    Vector3? SolveBallistics(Vector3 start, Vector3 end, float angle)
    {
        Vector3 toTarget = end - start;
        Vector3 toTargetXZ = new Vector3(toTarget.x, 0, toTarget.z);
        float x = toTargetXZ.magnitude;
        float y = toTarget.y;

        float g = Physics.gravity.magnitude;
        float angleRad = angle * Mathf.Deg2Rad;
        
        float cosTheta = Mathf.Cos(angleRad);
        float tanTheta = Mathf.Tan(angleRad);

        // Formula:
        // v^2 = (g * x^2) / (2 * cos^2(theta) * (x * tan(theta) - y))
        
        float denominator = 2 * cosTheta * cosTheta * (x * tanTheta - y);

        if (denominator <= 0)
        {
            return null; // Physically impossible to reach target with this angle (target too high/far relative to angle)
        }

        float vSq = (g * x * x) / denominator;
        float v = Mathf.Sqrt(vSq);

        // Reconstruct velocity vector
        Vector3 jumpDirection = toTargetXZ.normalized;
        Vector3 vy = Vector3.up * Mathf.Sin(angleRad) * v;
        Vector3 vx = jumpDirection * Mathf.Cos(angleRad) * v;

        return vx + vy;
    }
}
