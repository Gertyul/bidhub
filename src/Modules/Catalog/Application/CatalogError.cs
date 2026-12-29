using BidHub.Web;
using Microsoft.AspNetCore.Http;

namespace BidHub.Catalog.Application;

internal static class CatalogError
{
    public static readonly ApiError LotNotFound = new(
        StatusCodes.Status404NotFound, "lot_not_found", "The lot does not exist.");

    public static readonly ApiError LotNotEditable = new(
        StatusCodes.Status409Conflict, "lot_not_editable", "Only a draft or a returned lot can be changed.");

    public static readonly ApiError LotChanged = new(
        StatusCodes.Status409Conflict, "lot_changed", "The lot was changed in another window. Reload it and try again.");

    public static readonly ApiError LotAlreadyDecided = new(
        StatusCodes.Status409Conflict, "lot_already_decided", "This submission is no longer waiting for a decision.");

    public static readonly ApiError OwnLot = new(
        StatusCodes.Status403Forbidden, "own_lot", "You cannot moderate your own lot.");

    public static readonly ApiError StartTimePassed = new(
        StatusCodes.Status409Conflict,
        "start_time_passed",
        "The start time has already passed. Return the lot so that the seller can choose another time.");
}
