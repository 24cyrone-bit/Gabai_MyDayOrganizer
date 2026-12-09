using MongoDB.Bson;

namespace PersonalManagement.Services;

public static class AccountSession
{
    private const string UserIdKey = "AccountUserId";

    public static void SetUserId(ISession session, ObjectId userId) =>
        session.SetString(UserIdKey, userId.ToString());

    public static bool TryGetUserId(ISession session, out ObjectId userId) =>
        ObjectId.TryParse(session.GetString(UserIdKey), out userId) && userId != ObjectId.Empty;
}
