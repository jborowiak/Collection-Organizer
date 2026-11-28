namespace SugarBags.Domain;

/// <summary>Which side of the bag a photo shows. Optional; used for display order only.</summary>
public enum PhotoSide
{
    Front,
    Back,
    Other,
}

public enum IndexStatus
{
    Pending,
    Indexed,
    Failed,
}

/// <summary>What the user decided after a duplicate check.</summary>
public enum CheckDecision
{
    Duplicate,
    New,
}

/// <summary>How a query and a candidate were compared (architecture §2.4).</summary>
public enum MatchMode
{
    Visual,
    NameOnly,
}
