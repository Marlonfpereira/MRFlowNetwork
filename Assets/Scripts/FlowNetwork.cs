using UnityEngine;
using System.Collections.Generic;
using TMPro;

public class FlowNetwork : MonoBehaviour
{
    public static FlowNetwork instance;
    public TextMeshProUGUI maxCapacityText;
    void Awake()
    {
        instance = this;
    }

    [System.Serializable]
    public class Connection
    {
        public int id;
        public Node toNode;
        public Node fromNode;
        public float capacity;
        public float flow;
        public GameObject connectionObject;

        public Connection(Node source, Node target, float cap, GameObject connObj = null)
        {
            id = source.id * 1000 + target.id;
            fromNode = source;
            toNode = target;
            capacity = cap;
            flow = 0;
            connectionObject = connObj;
        }
    }

    [System.Serializable]
    public class Node
    {
        public int id;
        public GameObject nodeObject;
        public List<Connection> connections = new List<Connection>();

        public Node(int nodeId, GameObject nodeGO = null)
        {
            id = nodeId;
            nodeObject = nodeGO;
        }
    }

    public List<Node> nodes = new List<Node>();
    private int nextNodeId = 0;
    public class FlowStep
    {
        public Dictionary<int, float> connectionFlows = new Dictionary<int, float>();
    }

    public List<FlowStep> flowSteps = new List<FlowStep>();
    public Node AddNode(GameObject nodeObject = null)
    {
        Node newNode = new Node(nextNodeId++, nodeObject);
        nodes.Add(newNode);
        return newNode;
    }

    public bool RemoveNode(int nodeId)
    {
        Node nodeToRemove = GetNode(nodeId);
        if (nodeToRemove == null)
            return false;

        foreach (Node node in nodes)
        {
            node.connections.RemoveAll(c => c.toNode == nodeToRemove);
        }

        nodes.Remove(nodeToRemove);
        return true;
    }

    public bool RemoveNode(Node node)
    {
        if (node == null)
            return false;
        return RemoveNode(node.id);
    }

    public Connection AddConnection(int fromNodeId, int toNodeId, float capacity)
    {
        Node fromNode = GetNode(fromNodeId);
        Node toNode = GetNode(toNodeId);

        if (fromNode == null || toNode == null)
            return null;

        if (!fromNode.connections.Exists(c => c.toNode == toNode) && !toNode.connections.Exists(c => c.toNode == fromNode))
        {
            Connection newConn = new Connection(fromNode, toNode, capacity);
            fromNode.connections.Add(newConn);
            return newConn;
        }
        return null;
    }

    public Connection AddConnection(Node fromNode, Node toNode, float capacity)
    {
        if (fromNode == null || toNode == null)
            return null;
        return AddConnection(fromNode.id, toNode.id, capacity);
    }

    public Connection RemoveConnection(int fromNodeId, int toNodeId)
    {
        Node fromNode = GetNode(fromNodeId);
        Node toNode = GetNode(toNodeId);

        if (fromNode == null || toNode == null)
            return null;

        Connection conn = fromNode.connections.Find(c => c.toNode == toNode);
        if (conn != null)
        {
            fromNode.connections.Remove(conn);
            return conn;
        }
        return null;
    }

    public Connection RemoveConnection(Node fromNode, Node toNode)
    {
        if (fromNode == null || toNode == null)
            return null;
        return RemoveConnection(fromNode.id, toNode.id);
    }

    public void UpdateCapacity(int fromNodeId, int toNodeId, float newCapacity)
    {
        Node fromNode = GetNode(fromNodeId);
        Node toNode = GetNode(toNodeId);

        if (fromNode == null || toNode == null)
            return;

        Connection conn = fromNode.connections.Find(c => c.toNode == toNode);
        if (conn != null)
        {
            conn.capacity = newCapacity;
        }
    }

    public Node GetNode(int nodeId)
    {
        return nodes.Find(n => n.id == nodeId);
    }

    public void PrintNetwork()
    {
        foreach (Node node in nodes)
        {
            string connInfo = "";
            foreach (Connection conn in node.connections)
            {
                connInfo += $"(to Node {conn.toNode.id}, cap: {conn.capacity}, flow: {conn.flow}) ";
            }
            Debug.Log($"Node {node.id}: {connInfo}");
        }
    }

    public void FordFulkerson(Node source, Node sink)
    {
        if (source == null || sink == null)
        {
            Debug.LogError("Source or sink node is null.");
            return;
        }

        flowSteps.Clear();
        float maxFlow = 0;
        while (true)
        {
            Dictionary<Node, Connection> parentMap = new Dictionary<Node, Connection>();
            Queue<Node> queue = new Queue<Node>();
            queue.Enqueue(source);

            while (queue.Count > 0)
            {
                Node current = queue.Dequeue();
                foreach (Connection conn in current.connections)
                {
                    if (!parentMap.ContainsKey(conn.toNode) && conn.capacity - conn.flow > 0)
                    {
                        parentMap[conn.toNode] = conn;
                        queue.Enqueue(conn.toNode);
                        if (conn.toNode == sink)
                            break;
                    }
                }
            }

            if (!parentMap.ContainsKey(sink))
                break;

            float pathFlow = float.MaxValue;
            for (Node v = sink; v != source; v = parentMap[v].fromNode)
            {
                pathFlow = Mathf.Min(pathFlow, parentMap[v].capacity - parentMap[v].flow);
            }

            for (Node v = sink; v != source; v = parentMap[v].fromNode)
            {
                Connection conn = parentMap[v];
                conn.flow += pathFlow;

                // Find reverse connection
                Connection reverseConn = conn.toNode.connections.Find(c => c.toNode == conn.fromNode);
                if (reverseConn != null)
                {
                    reverseConn.flow -= pathFlow;
                }
                else
                {
                    // If no reverse connection exists, create one with negative flow
                    Connection newReverseConn = new Connection(conn.toNode, conn.fromNode, 0);
                    newReverseConn.flow = -pathFlow;
                    conn.toNode.connections.Add(newReverseConn);
                }
            }

            maxFlow += pathFlow;

            // Record the step
            FlowStep step = new FlowStep();
            foreach (Node node in nodes)
            {
                foreach (Connection conn in node.connections)
                {
                    step.connectionFlows[conn.id] = conn.flow;
                }
            }
            flowSteps.Add(step);
        }

        Debug.Log($"Max Flow: {maxFlow}");
        if (maxCapacityText != null)
        {
            maxCapacityText.text = $"Max Flow: {maxFlow}";
        }
    }

    public void ApplyStep(int stepIndex)
    {
        if (stepIndex < 0 || stepIndex >= flowSteps.Count) return;
        var step = flowSteps[stepIndex];
        foreach (var kvp in step.connectionFlows)
        {
            foreach (var node in nodes)
            {
                var conn = node.connections.Find(c => c.id == kvp.Key);
                if (conn != null)
                {
                    conn.flow = kvp.Value;
                    break;
                }
            }
        }
    }
}
