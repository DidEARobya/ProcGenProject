using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Serialization;

public struct TransformData
{
    public Vector3 Position;
    public Quaternion Rotation;
}
public class L_System : MonoBehaviour
{
    [FormerlySerializedAs("turtlePrefab")]
    [SerializeField]
    public GameObject TurtlePrefab;

    private GameObject _Turtle;

    private GameObject _TreeSystem;
    private GameObject _SierpinkskiSystem;
    private GameObject _DragonCurveSystem;

    [FormerlySerializedAs("lineLength")]
    [SerializeField]
    public float LineLength;
    [FormerlySerializedAs("iterations")]
    [SerializeField]
    public int Iterations;

    [FormerlySerializedAs("lineMaterial")]
    [SerializeField]
    public Material LineMaterial;

    private float _LineAngle;
    private string _Axiom;

    private LineRenderer _LineRenderer;

    protected Dictionary<char, string> RecursionRules;
    private Stack<TransformData> _Stack;

    private List<GameObject> _Lsystems;

    private string _ModelString;

    // Start is called before the first frame update
    private void Start()
    {
        _Lsystems = new List<GameObject>();

        _TreeSystem = GenerateRules("Plant");
        _TreeSystem.SetActive(false);
        _TreeSystem.name = "Tree";
        _Lsystems.Add(_TreeSystem);

        _SierpinkskiSystem = GenerateRules("Sierpinkski");
        _SierpinkskiSystem.SetActive(false);
        _SierpinkskiSystem.name = "Sierpinkski";
        _Lsystems.Add(_SierpinkskiSystem);

        _DragonCurveSystem = GenerateRules("DragonCurve");
        _DragonCurveSystem.SetActive(false);
        _DragonCurveSystem.name = "Dragon Curve";
        _Lsystems.Add(_DragonCurveSystem);
    }

    public void SpawnLSystem(Vector3Int position)
    {
        int rand = Random.Range(0, _Lsystems.Count);

        GameObject lsystem = Instantiate(_Lsystems[rand], position, Quaternion.identity);
        lsystem.SetActive(true);
        lsystem.name = _Lsystems[rand].name;

        Destroy(lsystem, 5f);
    }

    private void ResetVariables()
    {
        _Turtle = Instantiate(TurtlePrefab, TurtlePrefab.transform);

        if (_Turtle.GetComponent<LineRenderer>() != null)
        {
            _LineRenderer = _Turtle.GetComponent<LineRenderer>();
        }
        else
        {
            _LineRenderer = _Turtle.AddComponent<LineRenderer>();
        }

        _LineRenderer.useWorldSpace = false;
        _LineRenderer.positionCount = 0;
        _LineRenderer.material = LineMaterial;

        _LineRenderer.startWidth = 0.2f;
        _LineRenderer.endWidth = 0.2f;

        if (_Stack == null)
        {
            _Stack = new Stack<TransformData>();
        }

        _Stack.Clear();

        _Turtle.transform.position = Vector3.zero;
        _Turtle.transform.rotation = Quaternion.identity;

        if (RecursionRules == null)
        {
            RecursionRules = new Dictionary<char, string>();
        }

        RecursionRules.Clear();
    }
    private GameObject GenerateRules(string ruleSet)
    {
        ResetVariables();

        switch (ruleSet)
        {
            case "Plant":

                _ModelString = ruleSet;
                RecursionRules.Add('X', "F+[[X]-X]-F[-FX]+X");
                RecursionRules.Add('F', "FF");

                _LineAngle = 25;
                _Axiom = "X";
                break;
            case "Sierpinkski":
                _ModelString = ruleSet;
                RecursionRules.Add('F', "F-G+F+G-F");
                RecursionRules.Add('G', "GG");

                _LineAngle = 120;
                _Axiom = "F-G-G";
                break;
            case "DragonCurve":
                _ModelString = ruleSet;
                RecursionRules.Add('F', "F+G");
                RecursionRules.Add('G', "F-G");

                _LineAngle = 90;
                _Axiom = "F";
                break;
        }

        return GenerateString();
    }

    private GameObject GenerateString()
    {
        string temp = _Axiom;
        StringBuilder stringBuilder = new StringBuilder();

        for (int i = 0; i < Iterations; i++)
        {
            foreach (char c in temp)
            {
                if (RecursionRules.ContainsKey(c))
                {
                    stringBuilder.Append(RecursionRules[c]);
                }
                else
                {
                    stringBuilder.Append(c);
                }
            }

            temp = stringBuilder.ToString();
            stringBuilder = new StringBuilder();
        }

        return ApplyRules(temp);
    }

    
    #region MyCode
    private GameObject ApplyRules(string str)
    {
        int lrIndex = 0;

        switch (_ModelString)
        {
            case "Plant":

                foreach (char c in str)
                {
                    switch (c)
                    {
                        case 'X':
                            break;

                        case 'F':
                            Vector3 lastPosition = _Turtle.transform.position;
                            _Turtle.transform.Translate(Vector3.up * LineLength);

                            _LineRenderer.positionCount += 2;
                            _LineRenderer.SetPosition(lrIndex, lastPosition);
                            _LineRenderer.SetPosition(lrIndex + 1, _Turtle.transform.position);

                            lrIndex++;
                            break;

                        case '+':
                            _Turtle.transform.Rotate(new Vector3(0, 0, _LineAngle));
                            break;

                        case '-':
                            _Turtle.transform.Rotate(new Vector3(0, 0, -_LineAngle));
                            break;

                        case '[':
                            TransformData turtlePos = new TransformData();
                            turtlePos.Position = _Turtle.transform.position;
                            turtlePos.Rotation = _Turtle.transform.rotation;

                            _Stack.Push(turtlePos);
                            break;

                        case ']':
                            TransformData lastPos = _Stack.Pop();

                            _Turtle.transform.position = lastPos.Position;
                            _Turtle.transform.rotation = lastPos.Rotation;
                            break;

                    }
                }

                break;
            case "Sierpinkski":

                foreach (char c in str)
                {
                    switch (c)
                    {
                        case 'F':
                            Vector3 lastPosition = _Turtle.transform.position;
                            _Turtle.transform.Translate(Vector3.up * LineLength);

                            _LineRenderer.positionCount += 2;
                            _LineRenderer.SetPosition(lrIndex, lastPosition);
                            _LineRenderer.SetPosition(lrIndex + 1, _Turtle.transform.position);

                            lrIndex++;
                            break;

                        case 'G':
                            Vector3 lastPos = _Turtle.transform.position;
                            _Turtle.transform.Translate(Vector3.up * LineLength);

                            _LineRenderer.positionCount += 2;
                            _LineRenderer.SetPosition(lrIndex, lastPos);
                            _LineRenderer.SetPosition(lrIndex + 1, _Turtle.transform.position);

                            lrIndex++;
                            break;

                        case '+':
                            _Turtle.transform.Rotate(new Vector3(0, 0, -_LineAngle));
                            break;

                        case '-':
                            _Turtle.transform.Rotate(new Vector3(0, 0, _LineAngle));
                            break;

                    }
                }

                break;
            case "DragonCurve":

                foreach (char c in str)
                {
                    switch (c)
                    {
                        case 'F':
                            Vector3 lastPosition = _Turtle.transform.position;
                            _Turtle.transform.Translate(Vector3.up * LineLength);

                            _LineRenderer.positionCount += 2;
                            _LineRenderer.SetPosition(lrIndex, lastPosition);
                            _LineRenderer.SetPosition(lrIndex + 1, _Turtle.transform.position);

                            lrIndex++;
                            break;

                        case 'G':
                            Vector3 lastPos = _Turtle.transform.position;
                            _Turtle.transform.Translate(Vector3.up * LineLength);

                            _LineRenderer.positionCount += 2;
                            _LineRenderer.SetPosition(lrIndex, lastPos);
                            _LineRenderer.SetPosition(lrIndex + 1, _Turtle.transform.position);

                            lrIndex++;
                            break;

                        case '+':
                            _Turtle.transform.Rotate(new Vector3(0, 0, -_LineAngle));
                            break;

                        case '-':
                            _Turtle.transform.Rotate(new Vector3(0, 0, _LineAngle));
                            break;

                    }
                }

                break;
        }

        return _Turtle;
    }
#endregion
}
