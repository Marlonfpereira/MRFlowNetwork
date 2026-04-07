using UnityEngine;
using UnityEngine.Animations;
using System.Collections.Generic;
using Oculus.Interaction;
using Oculus.Interaction.HandGrab;
using UnityEngine.Rendering.Universal;
using TMPro;


public class NetworkManagement : MonoBehaviour
{
    const float DEFAULT_CAPACITY = 10.0f;
    public TextMeshProUGUI statusText;
    public GameObject nodPrefab;
    public GameObject indexNod;
    public GameObject connectionPrefab;
    private FlowNetwork.Node latestNode;

    private bool isCreating = false;
    private bool continuousCreation = false;
    private bool spawningNode = false;
    private bool spawningConn = false;
    private bool isConnecting = false;
    private bool isDeleting = false;
    private bool isEditing = false;
    private bool isShowingCapacity = true;
    private bool isPickingNodes = false;
    private FlowNetwork.Node sourceNode;
    private FlowNetwork.Node sinkNode;
    private int currentStep = 0;
    public TextMeshProUGUI stepText;
    private FlowNetwork.Connection latestConnection;

    private float initialHandY;
    private bool isAdjustingCapacity = false;

    public OVRHand rightHand;
    public OVRHand leftHand;
    public GameObject rightIndexTip;
    public GameObject leftIndexTip;
    public HandGrabInteractor handGrabInteractorR;
    private int snapLayer = 1;

    private Dictionary<string, (GameObject obj1, GameObject obj2, FlowNetwork.Connection conn)> drawnLineRenderers = new Dictionary<string, (GameObject, GameObject, FlowNetwork.Connection)>();

    void Awake()
    {
        indexNod = Instantiate(nodPrefab, Vector3.zero, Quaternion.identity);
        indexNod.name = "IndexNod";
        snapLayer = 1 << LayerMask.NameToLayer("Snap");
    }
    void Start()
    {
        LineRenderer lrndr = indexNod.AddComponent<LineRenderer>();

        lrndr.positionCount = 2;
        lrndr.SetPosition(0, Vector3.zero);
        lrndr.SetPosition(1, Vector3.zero);

        lrndr.startWidth = 0.015f;
        lrndr.endWidth = 0.006f;
        lrndr.material = new Material(Shader.Find("Sprites/Default"));
        lrndr.startColor = new Color(.8f, 1f, .8f, 0.5f);
        lrndr.endColor = new Color(.8f, 1f, .8f, 0.5f);
        lrndr.enabled = false;
    }

    void Update()
    {
        Vector3 controllerPos = rightIndexTip.transform.position;

        if (isCreating)
        {
            indexNod.transform.position = controllerPos;
            if (continuousCreation)
            {
                if (latestNode != null)
                {
                    indexNod.GetComponent<LineRenderer>().enabled = true;
                    indexNod.GetComponent<LineRenderer>().SetPosition(0, latestNode.nodeObject.transform.position);
                    indexNod.GetComponent<LineRenderer>().SetPosition(1, controllerPos);
                }
            }
            if (rightHand.GetFingerIsPinching(OVRHand.HandFinger.Index))
            {
                if (!spawningNode)
                {
                    spawningNode = true;
                    GameObject sphere = Instantiate(nodPrefab, controllerPos, Quaternion.identity);
                    sphere.name = "Node_" + FlowNetwork.instance.nodes.Count;
                    FlowNetwork.Node newNode = FlowNetwork.instance.AddNode(sphere);

                    if (continuousCreation)
                    {
                        if (latestNode != null)
                        {
                            FlowNetwork.Connection newConn = FlowNetwork.instance.AddConnection(latestNode, newNode, DEFAULT_CAPACITY);
                            GameObject lineObj = DrawLineBetween(latestNode.nodeObject, sphere);
                            newConn.connectionObject = lineObj;
                            if (newConn != null)
                            {
                                string key = latestNode.nodeObject.GetInstanceID() + "_" + sphere.GetInstanceID();
                                drawnLineRenderers[key] = (latestNode.nodeObject, sphere, newConn);
                            }
                        }
                        latestNode = newNode;
                        // DrawLineBetween(indexNod, latestNode.nodeObject);
                    }
                }
            }
            else
            {
                spawningNode = false;
            }
        }
        else
        {
            indexNod.transform.position = Vector3.zero;
        }

        if (isConnecting || isDeleting)
        {
            if (latestNode != null)
            {
                indexNod.GetComponent<LineRenderer>().enabled = true;
                indexNod.GetComponent<LineRenderer>().SetPosition(0, latestNode.nodeObject.transform.position);
                indexNod.GetComponent<LineRenderer>().SetPosition(1, controllerPos);
            }
            if (handGrabInteractorR.HasSelectedInteractable)
            {
                var selectedObj = handGrabInteractorR.SelectedInteractable.transform.parent.gameObject;
                if (!spawningConn && selectedObj != null && selectedObj.name.StartsWith("Node_"))
                {
                    indexNod.transform.position = selectedObj.transform.position;
                    if (latestNode == null)
                    {
                        latestNode = FlowNetwork.instance.nodes.Find(n => n.nodeObject == selectedObj);
                    }
                    else if (latestNode.nodeObject != selectedObj)
                    {
                        if (isDeleting)
                        {
                            FlowNetwork.Connection connToRemove = latestNode.connections.Find(c => c.toNode.nodeObject == selectedObj);
                            if (connToRemove != null)
                            {
                                RemoveLineBetween(latestNode.nodeObject, selectedObj);
                                latestNode.connections.Remove(connToRemove);
                            }

                            latestNode = null;
                            spawningConn = true;
                            indexNod.GetComponent<LineRenderer>().enabled = false;
                            return;
                        }

                        FlowNetwork.Node newNode = FlowNetwork.instance.nodes.Find(n => n.nodeObject == selectedObj);
                        FlowNetwork.Connection newConn = FlowNetwork.instance.AddConnection(latestNode, newNode, DEFAULT_CAPACITY);
                        if (newConn != null)
                        {
                            GameObject lineObj = DrawLineBetween(latestNode.nodeObject, newNode.nodeObject);
                            newConn.connectionObject = lineObj;
                            string key = latestNode.nodeObject.GetInstanceID() + "_" + newNode.nodeObject.GetInstanceID();
                            drawnLineRenderers[key] = (latestNode.nodeObject, newNode.nodeObject, newConn);
                        }
                        latestNode = null;
                        spawningConn = true;
                        indexNod.GetComponent<LineRenderer>().enabled = false;
                    }
                }
            }
            else
            {
                spawningConn = false;
            }
        }

        if (isEditing)
        {
            Collider[] hitColliders = Physics.OverlapSphere(controllerPos, .05f);
            if (hitColliders.Length > 8)
            {
                foreach (var collider in hitColliders)
                {
                    if (collider.CompareTag("Connection"))
                    {
                        var collidedConn = collider;
                        foreach (var kvp in drawnLineRenderers)
                        {
                            if (kvp.Value.conn.connectionObject == collidedConn.gameObject)
                            {
                                if (latestConnection != null && latestConnection.connectionObject != collidedConn.gameObject)
                                {
                                    latestConnection.connectionObject.GetComponentInChildren<TextMeshProUGUI>().color = Color.white;
                                }
                                latestConnection = kvp.Value.conn;
                                latestConnection.connectionObject.GetComponentInChildren<TextMeshProUGUI>().color = Color.yellow;

                                break;
                            }
                        }
                        break;
                    }
                }
            }

            if (leftHand.GetFingerIsPinching(OVRHand.HandFinger.Index) && latestConnection != null)
            {
                Debug.Log("Adjusting capacity for connection from " + latestConnection.fromNode.nodeObject.name + " to " + latestConnection.toNode.nodeObject.name);
                if (!isAdjustingCapacity)
                {
                    initialHandY = leftIndexTip.transform.position.y;
                    isAdjustingCapacity = true;
                }
                float currentY = leftIndexTip.transform.position.y;
                float deltaY = currentY - initialHandY;
                if (Mathf.Abs(deltaY) > 0.01f)
                {
                    float change = deltaY * 25f;
                    change = Mathf.Round(change * 2f) / 2f; // Round to nearest 0.5
                    Debug.Log("Adjusting capacity by " + change + " | Current capacity: " + latestConnection.capacity);
                    latestConnection.capacity = Mathf.Max(0, latestConnection.capacity + change);
                    FlowNetwork.instance.UpdateCapacity(latestConnection.fromNode.id, latestConnection.toNode.id, latestConnection.capacity);
                    initialHandY = currentY;
                }
            }
            else
            {
                isAdjustingCapacity = false;
            }
        }

        if (isPickingNodes)
        {
            isCreating = false;
            isConnecting = false;
            isDeleting = false;
            isEditing = false;

            if (handGrabInteractorR.HasSelectedInteractable)
            {
                var selectedObj = handGrabInteractorR.SelectedInteractable.transform.parent.gameObject;
                if (selectedObj != null && selectedObj.name.StartsWith("Node_"))
                {
                    FlowNetwork.Node selectedNode = FlowNetwork.instance.nodes.Find(n => n.nodeObject == selectedObj);
                    if (selectedNode != null)
                    {
                        if (sourceNode == null)
                        {
                            sourceNode = selectedNode;
                            sourceNode.nodeObject.GetComponent<Renderer>().material.color = Color.green;
                            statusText.text = "Source node selected: " + selectedNode.nodeObject.name + ". Now pick sink node.";
                        }
                        else if (sinkNode == null && selectedNode != sourceNode)
                        {
                            sinkNode = selectedNode;
                            sinkNode.nodeObject.GetComponent<Renderer>().material.color = Color.purple;
                            statusText.text = "Sink node selected: " + selectedNode.nodeObject.name + ". Ready to run Ford-Fulkerson.";

                            FlowNetwork.instance.FordFulkerson(sourceNode, sinkNode);
                        }
                    }
                }
            }
        }

        // Update line positions
        foreach (var kvp in drawnLineRenderers)
        {
            var (o1, o2, conn) = kvp.Value;
            if (o1 != null && o2 != null)
            {
                var lr = conn.connectionObject.GetComponent<LineRenderer>();

                lr.SetPosition(0, o1.transform.position);
                lr.SetPosition(1, o2.transform.position);

                float percent = conn.capacity > 0 ? Mathf.Clamp01(conn.flow / conn.capacity) : 0;
                lr.startWidth = 0.015f * (1 + percent * 2); // Base width grows with flow
                lr.endWidth = 0.006f * (1 + percent * 2);
                lr.startColor = Color.Lerp(new Color(1f, 1f, 1f, .5f), new Color(1f, 0f, 0f, .5f), percent);
                lr.endColor = Color.Lerp(new Color(1f, 1f, 1f, .5f), new Color(1f, 0f, 0f, .5f), percent);
                if (isShowingCapacity)
                {
                    conn.connectionObject.transform.position = (o1.transform.position + o2.transform.position) / 2;
                    conn.connectionObject.GetComponentInChildren<TextMeshProUGUI>().text = conn != null ? conn.flow.ToString("F1") + "/" + conn.capacity.ToString("F1") : "";
                }
                else
                {
                    conn.connectionObject.GetComponentInChildren<TextMeshProUGUI>().text = "";
                }
            }
        }
    }



    public void ToggleCreate(bool continuous = false)
    {
        Debug.Log("Toggle Create");

        if (isConnecting)
        {
            ToggleConnect();
        }
        if (isDeleting)
        {
            ToggleDelete();
        }

        if (!isCreating)
        {
            isCreating = true;
            continuousCreation = continuous;

            if (continuous)
            {
                statusText.text = "Creating connected nodes";
            }
            else
            {
                statusText.text = "Creating single node";
            }
        }
        else
        {
            statusText.text = "Select an action bellow";
            isCreating = false;
            indexNod.GetComponent<LineRenderer>().enabled = false;
            latestNode = null;
            continuousCreation = false;

            indexNod.transform.position = Vector3.zero;
        }
    }

    public void ToggleConnect()
    {
        Debug.Log("Toggle Connect");
        if (isCreating)
        {
            ToggleCreate(continuousCreation);
        }

        if (isDeleting)
        {
            ToggleDelete();
        }

        if (!isConnecting)
        {
            isConnecting = true;
            statusText.text = "Pick two nodes to connect";
        }
        else
        {
            isConnecting = false;
            statusText.text = "Select an action bellow";
            indexNod.GetComponent<LineRenderer>().enabled = false;
            latestNode = null;
        }
    }

    public void ToggleDelete()
    {
        Debug.Log("Toggle Delete");
        if (isCreating)
        {
            ToggleCreate(continuousCreation);
        }

        if (isConnecting)
        {
            ToggleConnect();
        }

        if (!isDeleting)
        {
            isDeleting = true;
            statusText.text = "Pick two nodes to delete a connection";
        }
        else
        {
            isDeleting = false;
            statusText.text = "Select an action bellow";
            indexNod.GetComponent<LineRenderer>().enabled = false;
            latestNode = null;
        }
    }

    public void ToggleEdit()
    {
        Debug.Log("Toggle Edit");

        if (!isEditing)
        {
            isEditing = true;
            isShowingCapacity = true;
            statusText.text = "Hover over a connection to edit";
        }
        else
        {
            isEditing = false;
            statusText.text = "Select an action bellow";
            if (latestConnection != null)
            {
                latestConnection.connectionObject.GetComponentInChildren<TextMeshProUGUI>().color = Color.white;
                latestConnection = null;
            }
            isAdjustingCapacity = false;
        }
    }

    public void ToggleCapacity()
    {
        Debug.Log("Toggle Capacity Display");
        isShowingCapacity = !isShowingCapacity;
    }

    public void PickFordFulkerson()
    {
        if (isPickingNodes)
        {
            isPickingNodes = false;
            statusText.text = "Select an action bellow";
            // indexNod.GetComponent<LineRenderer>().enabled = false;
            latestNode = null;
        }
        else
        {
            isPickingNodes = true;
            statusText.text = "Pick source node";
        }
        // FlowNetwork.instance.FordFulkerson();
    }

    public void MoveStep(int stepIndex)
    {
        currentStep += stepIndex;
        currentStep = Mathf.Clamp(currentStep, 0, FlowNetwork.instance.flowSteps.Count - 1);
        stepText.text = $"Step {currentStep}/{FlowNetwork.instance.flowSteps.Count - 1}";

        FlowNetwork.instance.ApplyStep(currentStep);
    }

    public GameObject DrawLineBetween(GameObject obj1, GameObject obj2)
    {
        if (obj1 == null || obj2 == null)
        {
            Debug.LogWarning("Cannot draw line: one or both GameObjects are null");
            return null;
        }

        string key = obj1.GetInstanceID() + "_" + obj2.GetInstanceID();

        if (drawnLineRenderers.ContainsKey(key))
        {
            Debug.Log("Line between " + obj1.name + " and " + obj2.name + " already exists");
            return drawnLineRenderers[key].conn.connectionObject;
        }

        GameObject lineObj = Instantiate(connectionPrefab);
        lineObj.name = "Line_" + obj1.name + "_" + obj2.name;
        var lookAt = lineObj.GetComponent<LookAtConstraint>();
        if (lookAt != null)
        {
            ConstraintSource source = new ConstraintSource
            {
                sourceTransform = Camera.main.transform,
                weight = 1
            };
            lookAt.AddSource(source);
            lookAt.constraintActive = true;
            lookAt.locked = true;
        }
        LineRenderer lrndr = lineObj.AddComponent<LineRenderer>();

        lrndr.positionCount = 2;
        lrndr.SetPosition(0, obj1.transform.position);
        lrndr.SetPosition(1, obj2.transform.position);

        lrndr.startWidth = 0.015f;
        lrndr.endWidth = 0.006f;
        lrndr.material = new Material(Shader.Find("Sprites/Default"));
        lrndr.startColor = new Color(.8f, .8f, .8f, 0.5f); ;
        lrndr.endColor = new Color(.8f, .8f, .8f, 0.5f); ;

        Debug.Log("Drew line between " + obj1.name + " and " + obj2.name);
        return lineObj;
    }

    public void RemoveLineBetween(GameObject obj1, GameObject obj2)
    {
        if (obj1 == null || obj2 == null)
        {
            Debug.LogWarning("Cannot remove line: one or both GameObjects are null");
            return;
        }

        string key = obj1.GetInstanceID() + "_" + obj2.GetInstanceID();

        if (drawnLineRenderers.ContainsKey(key))
        {
            var (o1, o2, conn) = drawnLineRenderers[key];
            Destroy(conn.connectionObject);
            drawnLineRenderers.Remove(key);
            FlowNetwork.instance.RemoveConnection(conn.fromNode, conn.toNode);
            Debug.Log("Removed line between " + obj1.name + " and " + obj2.name);
        }
        else
        {
            Debug.Log("No line exists between " + obj1.name + " and " + obj2.name);
        }
    }
}
